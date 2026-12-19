# CLAUDE.md — Azure Dreams Reimagined

Remake em Unity do jogo de PlayStation 1 **Azure Dreams** (Konami, NTSC-U `SLUS_006.14`).
O objetivo é recriar o jogo fiel ao original (dados, regras, textos, layout da cidade e da torre),
com gráficos e mídia redesenhados.

## Regra de ouro: "original" = fonte extraída

Quando o usuário pedir algo **original** (texto, regra, tabela, stats, posição, timing, som, sprite),
**não invente**: busque nas fontes extraídas, nesta ordem:

1. `../azure-dreams-decomp-master/` — reconstrução em **C** do código do jogo (`src/`, `include/`, `docs/`, `tools/`).
   É a referência de lógica: fórmulas, tabelas, IA, eventos, máquinas de estado.
2. `../extracted_assets/` — dados e gráficos já extraídos do disco (texturas, VRAM, áudio, modelos, `azure_main/items_and_spells.json` etc.).
3. Pastas do disco na raiz: `../MAIN`, `../TOWN`, `../DUNGEON`, `../STR`, `../STRT`, `../SLUS_006.14`.
   Disco original: `../Azure Dreams.bin` (+ `.cue`).
4. `../community/` e `Documentation/Community/` — guias/planilhas da comunidade (úteis, mas **provisórios**: confirmar contra o decomp).
5. `../Azure Dreams (USA) Game Manual.pdf`, `../pro_grammar's RNG guide to Azure Dreams.txt`.

Se não houver evidência na fonte, diga isso e marque o que for suposição.

## Mapa de pastas do workspace (`Projetos Pessoais/Azure/`)

| Pasta | O que é | Usar? |
|---|---|---|
| `Azure Dreams Reimagined/` | **Este projeto Unity** (repositório git) | sim — aqui se programa |
| `_Redesigned assets/` | Arte/mídia **nova** (Genus, Portraits, item_icons, music) | sim — fonte dos assets redesenhados |
| `azure-dreams-decomp-master/` | Decompilação em C | sim — referência de lógica original |
| `extracted_assets/` | Saída dos extratores (raw) | sim — referência de dados originais |
| `extracted_assets/reimagined_pipeline/` | Intermediários dos scripts `Tools/` (antigo `Extracted/` do projeto) | só via Tools |
| `AzureDreams/` | Core C# puro (`AzureDreams.Core`) compilado para `Assets/Plugins/AzureDreams.Core.dll` | via `Tools/sync_core.py` |
| `Builds/` | Builds WebGL gerados (fora do projeto Unity) | saída |
| `Tools/` (raiz) | Ferramentas externas (ffmpeg, Noesis, NinjaRipper, timmy) | utilitários |
| `Old Files/` | Arquivos aposentados (fontes .m4a, gravações da OST) | só consulta |
| `extracted_assets/music_rendered/` | As 57 sequências de música renderizadas do disco (+ variações) | referência |
| `bkp/` | Backup antigo | **NUNCA usar** |
| `azure-decomp*`, `azure-main`, `extracted`, `extracted_re`, `*.iso` | Tentativas antigas de extração | evitar; preferir as fontes acima |

## Projeto Unity

- Editor **Unity 6000.6.7f1** (ver `ProjectSettings/ProjectVersion.txt`). Alvo principal: **WebGL**.
- Cenas principais: `Assets/AzureDreams/Scenes/ReimaginedDemo.unity` (cidade/torre), `MonsterTower.unity`,
  `Monsbaiya.unity`, interiores em `Scenes/Interiors/Interior_XX_*.unity` (um por prédio, ID do modelo original).
- Pacotes: Input System (embutido em `Packages/com.unity.inputsystem`), Timeline (embutido), Localization, uGUI, TextMesh Pro, Test Framework.

### Estrutura de `Assets/`

- `AzureDreams/` — tudo do jogo:
  - `Scripts/` — runtime (`AzureDreams.Runtime.asmdef`). `TowerGameController` é uma classe `partial`
    dividida em muitos arquivos `TowerGameController.<Feature>.cs` (lojas, NPCs, histórias, título, ações…).
    Adicione features novas como novo arquivo partial, não inchando os existentes.
  - `Scripts/Rendering/` — renderização estilo PSX (paletas indexadas, `PsxSpriteRenderer`).
  - `Shaders/` — `PsxIndexed`, `PsxVertexSnapAffine`, `PsxColorQuantization`, `TownCaptured`, etc.
  - `Resources/` — carregado por `Resources.Load` **por caminho** (ex.: `Town/Retail/...`, `Tower/...`, `Sfx/Retail`).
  - `Data/`, `Definitions/` (ScriptableObjects), `Prefabs/`, `Sprites/`, `Textures/`, `Models/`, `Audio/`, `Fonts/`, `Videos/`.
- `StreamingAssets/` — carregado por URL em runtime (`Title/`, `Media/` [Portraits, Music, Prologue, Manual], `Monsters/Community`).
  Tudo aqui vai para o build: **não colocar dados brutos/diagnóstico**.
- `Scripts/` (legado, via `AzureDreams.Runtime.asmref`) — ainda referenciado por prefabs; não remover sem migrar.
- `Textures/` (raiz) — TIMs da dungeon usados pelos materiais em `AzureDreams/Materials`.
- `Resources/FX/` — prefabs de efeitos (`Resources.Load("FX/...")`).
- `Editor/` — importadores e builders (`AzureDreams.Editor.asmdef`), `BuildConfigurator`, `CloudflareWebBuild`.
- `Tests/` (EditMode em `Tests/Editor`, PlayMode, `ArchitectTowerPlayMode`) e `CoderTests/`.

### Outras pastas do projeto

- `Tools/` — scripts Python do pipeline de extração/importação. Usam
  `PROJECT = Path(__file__).parents[1]` e `WORKSPACE = PROJECT.parent`; alguns usam `Path.cwd()` e devem
  ser rodados **a partir da raiz do workspace** (`Azure/`). Intermediários vão para
  `../extracted_assets/reimagined_pipeline/`, nunca para dentro do projeto.
- `Tools/sync_core.py` — testa e recompila o core C# (`../AzureDreams`) e copia a DLL para `Assets/Plugins`.
- `Tools/package_webgl.py <build> <destino>` — empacota um build WebGL (Cloudflare).
- `Tools/adsnd/` — renderizador da música original (driver de som + SPU em C) e scripts de exportação.
- `Documentation/` — notas técnicas por tema (torre, cidade, render, sprites, WebGL). Atualize quando mudar o sistema descrito.

## Modo Clássico × Reimagined

O jogador escolhe em **Configurações → Estilo do jogo** (salvo em `PlayerPrefs` `ad_asset_mode`; padrão Reimagined).
Código central: `Scripts/AssetMode.cs` (+ `TowerGameController.AssetMode.cs`, que limpa caches e recarrega a música ao trocar).

- **Original fica no caminho normal; o redesenhado usa o MESMO caminho relativo dentro de uma pasta `Reimagined`:**
  - `Assets/AzureDreams/Resources/Reimagined/<caminho>` → carregado por `AssetMode.Load<T>(caminho)`
    (use sempre `AssetMode.Load`, nunca `Resources.Load`, no runtime).
  - `Assets/StreamingAssets/Media/Reimagined/<caminho>` → resolvido por `AssetMode.ResolveMedia` (retratos, imagens, música).
- Reimagined usa a versão nova se existir e cai no original; Clássico nunca lê a camada `Reimagined`.
- `Resources/Reimagined/media_overlay.txt` indexa a camada de mídia (WebGL não lista StreamingAssets). É gerado pelo
  editor (`ReimaginedMediaManifest`: ao importar, antes do build e no menu *Azure Dreams > Rebuild Reimagined Media Manifest*).
  Linha com `\t*` = arquivo só-Reimagined (no Clássico não aparece nada / o código usa o fallback original).
- **Músicas:** Clássico = `Media/Music/<cue>.ogg`, **renderizadas do próprio disco** (sequências KDT + bancos VAB)
  por `Tools/adsnd` (ver o README de lá; mapeamento cue → sequência em `export_classic.py`). Cada arquivo é um
  ciclo exato do loop, sem emenda. Reimagined = `Media/Reimagined/Music/<cue>.ogg|.mp3`.
  Fanfarra de level-up: `Resources/Music/LevelUp` (+ camada Reimagined).
- **Ícones de item:** Clássico = 16px do ADStateDisplay/atlas original; Reimagined = `Resources/Reimagined/Items/<nome>.png`.
- Efeitos gráficos (pós-processamento/shaders PSX) são uma opção **separada**, não fazem parte do modo.
- Para adicionar arte nova: coloque o arquivo com o mesmo nome/caminho do original dentro de `Reimagined/`. Não sobrescreva
  o original. Fontes brutas (m4a, PNG gigante) ficam em `../_Redesigned assets`; o que sai de uso vai para `../Old Files`.

## Dias e ida à torre
- Cada retorno da torre avança um "dia" (`town.story.day`, em `FinishManagedTowerRun`). Original: `into_dn_door_jobs` (`apply_building_pending_updates`, `clear_resident_bit_patterns`).
- Obras do Tonka (e a fonte da Nico) ficam pendentes ao pagar (`town.construction.pending`, `town.construction.fountain.pending`) e só ficam prontas em `ApplyPendingConstruction`, no retorno. Só uma encomenda por vez; pendente não conta como construído.
- Passos de história que o `town_event_reference.json` coloca em dias diferentes usam `StoryNewDay(rota)`.

## Torre retail (mapas, tiles, backdrop)
- `Tools/extract_tower_retail.py` extrai de `DUNGEON/DUNGEON.BIN` + `SLUS_006.14` para `Resources/Tower/Retail/`: tilesets `geometry_29/2a/2b` (tipos 0x29 andares aleatórios, 0x2A arena do Beldo, 0x2B andares 1-2), layouts fixos `layout_NN`, `floor_variants` (variante de textura por andar), atlas `tiles_vNN`/`tiles_t1`/`tiles_t2` (um quadro 256x256 por tpage+CLUT), `water_*` (faixa animada) e `backdrop_NN`.
- `RetailTowerFloor.cs`: transliteração de `generate_floor_layout` (salas, corredores de 2 tiles, degraus, pilares, portas) e do `sample_terrain_surface_height`. Andar 1 = layouts 3/6/7/8, andar 2 = layout 2, andar 40 = layout 1; demais = gerador aleatório. Andar 31 desliga a sala-covil (registro da visão do Beldo; a correção da armadilha continua em `PlaceBeldoVision`).
- `TowerGameController.RetailFloorMesh.cs`: malha dos tiles como `render_map_cell_mesh.c` (faces dos dois ramos de visibilidade, oclusão pelo vizinho) e backdrop cilíndrico de `depth_strip_projection_g00337.c`.
- Protótipo Python (validação visual) em `extracted_assets/tower_research/`.

## Convenções

- **Nunca** mover/renomear asset dentro de `Assets/` sem o `.meta` junto (quebra GUIDs).
  Antes de remover um asset, verificar GUID em `.unity/.prefab/.mat/.asset` e strings em `Resources.Load`/StreamingAssets.
- Duplicatas dentro de `Assets/` costumam ser **intencionais** (mesmo frame em várias animações, mesma
  geometria em vários prédios, carregados por caminho). Não deduplicar sem trocar o carregamento.
- Builds, zips, logs, `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `.csproj/.slnx` e `.vs/` não são versionados.
- Código novo em C# com namespace do projeto; dados editáveis via ScriptableObject; sem física Rigidbody no grid.
- Textos e IDs de personagens/monstros/itens seguem os nomes do jogo original (ex.: Koh, Kewne, Nico, Cherrl, Selfi, Wreath).
- Responder ao usuário em **português**.

## Verificação

- Rodar testes pelo Test Runner (EditMode + PlayMode) ou CLI:
  `Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/PlayMode.xml`.
- Para mudanças visuais, abrir a cena e conferir em Play; registrar resultado em `Documentation/` quando relevante.

## Portas dos interiores, piscina e mortes de monstros

- Saída de cada interior = tapete azul com seta (página de textura 149, UV ~0.25,0.63) na parede da frente. Centros em `RetailInteriorDoors` (KohHome.cs); Koh nasce 2 casas para dentro (`InteriorDoorInward`). A piscina é a exceção: o tapete fica na borda de cima da plataforma e Koh entra para baixo (+z).
- `heights.bytes` da piscina é gerado por `Tools/build_pool_heights.py`: plataforma (y=1) andável, água (y=0.75) andável só na piscina restaurada; o gramado de fora fica bloqueado.
- Mortes de monstros: `MonsterDefeatPresenter.cs` reproduz os callbacks retail (fade aditivo de 16 ticks padrão; Cyclone estica; Mandara/Unicorn piscam; Kraken/Kid pulam; Baloon estoura, gira pela tela e cai). SFX 0x806 (Ifrit/Manoeva) e 0x807 (Baloon) extraídos com `extract_retail_sfx.py`.
- NPCs da cidade: o retail desenha moradores como sprites. Coppe/Bet/Barry/Tonka usam `OriginalTownSpriteView` (sprites em `Resources/Town/Residents/OriginalSprites`); Silver usa os sprites "Grandpa" (`RacetrackResidentSpriteView`).

## Academia (Gym)

- `TowerGameController.Gym.cs`. Overlay da cena no TOWN.BIN 0x470000 (VA 0x80010000); tabela de falas em 0x8001159C (falantes 0x34 caçador do bar, 0x29/0x2A Irmãos Kim, 0x10 Barry, 0x3E, 0x45, 0x2D); textos em 0x473000 (VA 0x80017874 = arquivo - 0x45B78C).
- Minigame = overlay ovl_79617c (VA = arquivo - 0x776000 + 0x80000000): pistas X 800/896/992 em Y 0x380, barra sai de X 0x2A0, intervalo max(1, 32 - recorde/10) ticks, recorde mínimo 20 (`gym.record`). SFX 0x506/0x512/0x525.
- Posições dos NPCs ainda não decodificadas (registros OSETDT da cena); os Irmãos Kim não têm sprite extraído e usam o prefab do caçador.

## Cassino

- `TowerGameController.Casino.cs`. Interior_2b_casino_1 (entrada pela rua) = caça-níqueis; Interior_06_casino_2 = roleta com trampolim. Passagem: 2b (9.5, 15.5) ↔ 06 (23.5, 16).
- Overlay ovl_79ded0: VA = arquivo - 0x77D800 + 0x80000000. Rolos em 0x800244B8, pagamentos em 0x800244E8 (7=200, sino=50, kiwi=20, laranja=8, rosa=4, azul=3, verde=1, x100 G x moedas).
- Os rolos são a textura capturada page_134 (linhas 128-223), redesenhada em tempo real a partir dos símbolos do topo da página (draw_scrolling_column).
- Roleta: 3 botões x6/x3/x2 (X 0x460/0x4E0/0x560, Y 0x360); roda em (13.5, 13.5), setores por ângulo & 0x7FF = 2,1,2,1,2,0. Prêmios saem como moedas de 100/1.000/10.000 G que Koh precisa pegar.
- Falas: roteiros no TOWN.BIN 0x464000 (roleta) e 0x466000 (caça-níqueis). Malhas originais da roda, alavanca e botões não foram extraídas (feitas com primitivas).

## Teatro (comédia de Fon e Dodo) e sons de cena

- Roteiro do show: TOWN.BIN 0x4B7D8A-0x4B9238. × concorda, ○ retruca; erro ao concordar = 0x8001C129, ao retrucar = 0x8001C1E5, demora = 0x8001C29B (bronca + pancada). A linha "Calm down" aceita as duas respostas; "Don't stop me!" pede concordar.
- Cada cena da cidade tem seu próprio banco VAB para os sons 0x7xx: teatro = TOWN.BIN 0x4A2800 (700 aplauso, 701 risadas, 702), cassino = 0x45A000 (700, 701 clique da roleta). `extract_retail_sfx.py --scene theater 700 701 702` gera `Sfx/Retail/Theater700.wav` etc. Os 0x7xx do banco da torre (700/701.wav) não valem para a cidade.

## Elevador da segunda torre (andar 2)

- `TowerGameController.SecondTowerElevator.cs`. O layout 2 tem quatro anéis iguais; o elevador normal fica no centro do anel nordeste (55, 9) e o extra no centro do anel noroeste (8, 9), que recebe o tile de base do elevador (kind 1) em `TowerFloorManager`.
- Lacrado (centro cinza + símbolo da Seal trap, mensagem ao pisar) até `tower.beldo_defeated`. Liberado, leva à segunda torre (ver abaixo); não conta para o recorde de andar da torre principal.

## Segunda torre (modo de dungeon 2 do retail)
- `TowerGameController.SecondTower.cs` + `SecondTowerItems.cs`. Andares internos 41–140 = 1º–100º da segunda torre (`SecondTowerFirstFloor`/`SecondTowerTopFloor`, `EffectiveTowerFloor`). No 100º não há elevador; elevador/go-up mostram "No more floors above you!" (texto do DUNGEON.BIN).
- Retail (`setup_dungeon_floor_encounters`, generate.c): sem eventos/andares especiais (12, 15, 25, 31/40, visitantes do 2º só rodam no modo 0); música = `rng & 7` a cada andar; 4 grupos de monstros, espécie aleatória DRAGON..MAXIMUM, nível = andar + (rng&1) (máx. 99); no 1º andar rola os 4, depois grupos 2,3 viram 0,1 e 2,3 são novos (`RollTowerSpecies`, `SecondTowerMonsterLevel`).
- Itens: `mark_category_items_flag_400(2)` + `shuffle_enabled_item_category_pointers` — ervas, frutas, sementes, bolas, pergaminhos, sinos, óculos e lupas ficam não identificados com nomes de aparência embaralhados (strings +0x0C dos registros em SLUS 0x80073414, ex. "Erva vermelha"). Identifica o tipo ao usar ou com Óculos da Verdade; estado salvo em `tower2.item_seed`/`tower2.known_items`; zera ao voltar à cidade.
- Loot: tabela ponderada retail (raridade flags&0x3000 → 0x80/0x55/0x20/1; flag 0x40 = só no modo 2: ervas Poison/Paralyze/Sleep/Harash/Horrey/Shomuro, Pita, Big Pita, Geropita, sementes Lar/Slow/Tovar, Flat/Alchemic, Focus Loupe, Trained Wand). Ouro: orçamento andar×200 (± metade) em pilhas ouro 160–240 / prata 80–120 / cobre 16–24 (`place_floor_gold`). Ovos: todos os ovos da torre + Picket e U-Boat (flag 0x40 na categoria 19).
- HUD: número do andar tingido de azul (draw_mode 1, cor 0x202080). Quake/tempo limite vale também na segunda torre.
- Entrada retail real: marcador tipo 4 em (8,8) no andar 2 com flag 0xA2 + item 0x0C/8 (Balloon); o port usa o elevador em (8,9) liberado por `tower.beldo_defeated` (pedido do usuário).

## Gráficos das garotas / Noise / Cyclone
- `Town_Selfi.png` (cidade e 2º andar) recomposto com o chapéu e o cajado do sheet "Selfi & Ghosh" (partes da torre, escala 42/23 do sprite antigo). Original em `~/edits/orig/Town_Selfi.png`.
- Retratos conferidos (AdResourcesDumper): Nico = cabelo verde/patins (NicoSpriteView está certo), Weedy = chapéu azul/avental amarelo, Mia = verde/óculos. **Vivian usa o próprio retrato (`Vivian_variant0_frame0.png`, 112x128) como sprite de cidade — errado, falta extrair o sprite de cidade dela dos pacotes `TownCharacterPackages` (sem paletas ainda).**
- Noise: `MonsterTurnSpriteView` mantém o atlas `NoiseActions.png` (64px, flauta em todos os quadros) em vez do dump indexado `monster_17`, que perde a flauta na maioria dos quadros de andar/ataque. Mesma regra do Cyclone (`KeepsAuthoredAtlas`).
- Cyclone (advance_backward_forward_motion): recua ~0,18, avança girando (passa pelas 8 direções), dois redemoinhos translúcidos (efeitos 0x30, 8 passos de paleta) e som 0x80E (`RetailSfx.CycloneDash`; 80E/808 extraídos).

## Móveis da casa do Koh (loja geral) e cena do banho — engenharia reversa
- Fonte: malha real capturada de cada casa em `Town/Interiors/Interior_0N_koh_house_N/geometry.json` (mesmo referencial de grade usado por `BathPoints`/`Beds`/`BedroomDoors`/`HutLinks` em `TowerGameController.KohHome.cs`). Sem .NET/emulador disponível neste ambiente para rodar PSXPrev/Ghidra interativo, então a extração foi feita analisando a altura máxima de cada célula da grade (paredes/pilares = 3, objetos fixos = 0,5–2, piso livre = 0) e os clusters de vértices por material (page/clut).
- `TowerGameController.KohHomeDecor.cs` (`HomeDecorationSlots`): os pontos antigos eram "inventados" (comentário do próprio código: "free floor display points"). Recalculados a partir da malha real — células de piso plano (altura ~0), com vizinhança também livre, fora da cama, do box do banho e das portas. Resultado: casa 1 = 8 pontos (antes 9), casa 2 = 19, casa 3 = 30. Não existe (ou não foi localizada no decomp, que ainda não tem essa função decodificada) uma tabela original de "item X vai na posição Y"; o jogo retail provavelmente distribui os móveis comprados nessas mesmas células livres de forma sequencial, que é o que o código já faz.
- Banho: a análise antiga (posição da tina na malha da casa) foi superada em 2026-12-01: o banho original é um recorte separado, ver a seção "Banho da casa do Koh (original, 3 níveis)" no fim deste arquivo.
- Nada disso foi testado no Unity Editor.

## Koh esticado na torre (corrigido)
- `KohSpriteView.ConfigurePresentation`: aplicava `scale.y *= _uprightHeightScale`, onde `_uprightHeightScale = 1/cos(pitch)` (≈1,8× no pitch de 56,25° da torre, ≈1,74× no interior, ≈1,22× na cidade). A intenção era compensar o "achatamento" natural de um billboard eixo-Y visto de cima, mas o jogo retail nunca fazia essa correção — os sprites originais simplesmente não compensam o pitch da câmera. O resultado no remake era o Koh ficando visivelmente mais alto que o tamanho autoral, a ponto de atravessar vigas/decorações de parede na torre (relatado pelo usuário com print).
- Removida a aplicação ao `scale.y` do próprio sprite do Koh; `_uprightHeightScale` continua calculado e é usado só em `LiftHandPosition` (deslocamento da mão ao carregar objeto, só na cidade), que não foi alterado. Tamanho do Koh agora fica fixo na escala autoral (`_baseVisualScale`), independente do pitch da câmera.
- Não testado no Unity Editor.

## Autorun (menu de configurações)
- `TowerGameController.Settings.cs`: nova opção "Autorun" / "Correr automático" entre "Game style" e "Graphics Effects" (linha 4 do menu). Liga/desliga com a mesma tecla de confirmar/horizontal das outras opções. Salvo em `PlayerPrefs` (`ad_settings_autorun`), default ligado (`_autorun = true`).
- Descrição fixa abaixo do botão, como a de "Game style": "If on, Koh always runs in town." / "Se estiver ligada, Koh sempre corre na cidade."
- `TowerGameController.cs`: `MoveInTown(direction, Time.deltaTime, runHeld || _autorun)` — com autorun ligado, Koh corre sempre na cidade mesmo sem segurar a tecla de correr; segurar a tecla continua funcionando normalmente se autorun estiver desligado. Não mexe no comportamento de passar turnos na torre (`runHeld` continua vindo só da tecla ali).
- Não testado no Unity Editor.

## Arco de entrada da torre (1º andar) bloqueando passagem (corrigido)
- `TowerGameController.Entrance.cs`: o portal/arco de entrada do 1º andar (`CreateInnerTowerDoor`, as "Tower inner double doors" do print do usuário — a estrutura com cortina vermelha logo na entrada) ficava bloqueando aquela casa de grade pra sempre depois da cutscene de chegada.
- `CrossesClosedTowerDoor` só checava se `_innerTowerDoor` existia e estava ativo — nunca checava se a porta estava de fato aberta ou fechada. Em `PlayTowerArrival`, a porta fecha (`door.SetOpen(0f)`) no fim da cutscene, mas a referência `_innerTowerDoor` só era limpa no caminho raro (andar gerado sem parede fixa); no caminho normal (andar fixo, `_towerEntranceWidth == 1`, que é o caso do 1º andar) ela nunca era limpa — então aquela casinha específica ficava bloqueada pro resto do andar, pro Koh e pros monstros igual.
- Corrigido: depois da cutscene, `_innerTowerDoor` é zerada também nesse caminho normal, então o arco volta a ser só cenário (igual qualquer outra decoração da torre) e a passagem libera.
- Backup em `~/edits/orig/TowerGameController.Entrance.cs.bak`. Não testado no Unity Editor.

## Raio dos familiares/ovos estocados na Monster Hut (corrigido)
- `TowerGameController.Summoning.cs`, `AddStoredFamiliarLight`: usava `frames[^1]` de `FamiliarLightFrames()`, o último quadro da animação de "tirar familiar do saco" (`PresentFamiliarSummoning`) — esse quadro tem o potinho/saco marrom desenhado junto na parte de baixo do sprite, certo pra animação, mas errado aqui: ao usar como raio estático em cima de um familiar já parado (ou de um ovo), sobrava um potinho flutuando grudado nele.
- Criado `StoredFamiliarBeamSprite()`: recorta só o raio de dentro do mesmo quadro (`SummoningSheet.png`), parando exatamente no corte transparente que já existe entre o raio e o potinho na folha original — sem potinho, do jeito que aparece no jogo retail (print do usuário: só o facho de luz subindo, sem nada embaixo).
- `AddStoredFamiliarLight` agora recebe o alvo (familiar OU ovo) e compensa a escala do pai antes de anexar o raio, porque o sprite do ovo (`CreateEggView`) é escalado em runtime (os familiares já ficavam em escala 1, então isso não muda nada pra eles).
- `TowerGameController.KohHome.cs`, `RefreshHutMonsters`: ovos guardados na Monster Hut (`TryReadHutEgg`/`CreateEggView`) não tinham raio nenhum antes — chamada adicionada ali também, igual já acontecia pros familiares já eclodidos.
- Backups em `~/edits/orig/TowerGameController.Summoning.cs.bak` e `TowerGameController.KohHome.cs.bak2`. Não testado no Unity Editor.

## Ícones "blue_cape" e "trap" (Reimagined/Items)
- Faltavam em `Assets/AzureDreams/Resources/Reimagined/Items/` (usados por `ReimaginedItemSprite`, que é o único ponto do código que lê essa pasta, tanto pro item no chão quanto no inventário/loja). As artes-fonte já estavam em `_Redesigned assets/item_icons/blue_cape.png` e `trap.png` (1254×1254, RGBA, já com fundo transparente, mesmo padrão dos outros ícones dessa pasta).
- Gerados `blue_cape.png`/`trap.png` em 128×128 RGBA (redimensionamento Lanczos a partir da arte-fonte, sem recorte — o conteúdo já ocupa quase todo o canvas 1254×1254, igual aos demais ícones da pasta), batendo com o tamanho de todos os outros ícones já existentes em `Resources/Reimagined/Items/` (herb, scroll, sword, roses etc., todos 128×128). `.meta` criado espelhando as configurações de importação de `herb.png.meta` (textura padrão, não comprimida sRGB, sprite criado em runtime via `Sprite.Create`), com GUID novo para cada um.
- Não mexi no atlas clássico (`GroundItemIcons.png`, 16×8 células de 144×144 = ícones originais do PS1 em 9×): "blue_cape" já tem slot reservado lá (índice 29 em `GroundIconNames`) com a arte real extraída do jogo; "trap" não está nessa lista (só existe como ícone Reimagined).
- Não testado no Unity Editor.

## Shaders: bug no warp afim e novo toggle "PS1 vertex wobble" no menu de gráficos
- Levantamento dos shaders em `Assets/AzureDreams/Shaders/` e `Resources/Shaders/` via GUID (não pelo nome do shader, que não aparece nos `.mat`): `PsxVertexLit.shader` está em ~45 materiais (pisos/paredes da torre, prédios/NPCs da cidade gerada), `PsxIndexed.shader` em 255 materiais (texturas CLUT do retail), `FusionGlow.shader` é instanciado por script (fusão de monstros), e `PsxVertexSnapAffine.shader` **não é usado em nenhum material** — só existia solto na pasta, sem nada aplicando-o.
- **Bug corrigido em `PsxVertexSnapAffine.shader`**: a deformação "afim" (que imita a falta de correção de perspectiva da PS1 nas texturas) estava com a matemática invertida. O vértice fazia `uv * (1/w)` e o fragment desfazia com `uv / (1/w)` — mas a interpolação de hardware já divide por `w` e multiplica de volta por `w` do pixel; pré-multiplicar por `1/w` (em vez de por `w`) faz a conta sair errada (um `w²` sobrando), gerando uma deformação sem relação com o efeito pretendido. Corrigido para `uv * w` no vértice e `uv / w` no fragment (w recuperado via o truque clássico de passar `clipPos.w` como variável interpolada).
- **Novo**: como esse shader de exemplo não estava em uso, em vez de aplicá-lo a materiais eu levei a mesma lógica (corrigida) de vertex-snap + warp afim para dentro dos dois shaders que o jogo already usa de verdade (`PsxVertexLit.shader` e `PsxIndexed.shader`), controlada por **propriedades globais de shader** (`_PSXVertexSnapResolution`, `_PSXAffineWarpStrength`, setadas via `Shader.SetGlobalFloat`) em vez de propriedades por material — assim um único toggle no menu afeta todas as superfícies de uma vez, sem precisar trocar material de cada objeto.
  - `PostProcessingController.cs`: novos campos `psxVertexSnap`/`vertexSnapResolution` e `psxAffineWarp`/`affineWarpStrength`, método `ApplyPsxVertexGlobals()` (chama `Shader.SetGlobalFloat`, 0 = desligado = visual inalterado), incluído em `OnEnable`, `ApplyPrefabPreset` e no preset "Pixel Art" (que agora liga os dois por padrão).
  - `TowerGameController.Graphics.cs` (`DrawGraphicsSettings`): dois novos controles — "PS1 vertex snapping" (resolução do encaixe, 60–480) e "PS1 affine texture warp" (força, 0–1) — do lado dos outros efeitos "retro" (quantização de cor, CRT). Chama `effects.ApplyPsxVertexGlobals()` a cada frame que o menu está aberto.
  - As mesmas propriedades globais foram adicionadas também em `RetailTowerTile.shader` e `RetailTowerTranslucent.shader` (piso/parede dos andares com layout retail capturado, `TowerGameController.RetailFloorMesh.cs`) — sem isso, o andar da torre debaixo do jogador ficaria de fora do efeito, já que ele usa esses dois shaders e não `PsxVertexLit`/`PsxIndexed`. `RetailTowerBackdrop.shader` (o cilindro de fundo) ficou de fora de propósito: ele já segue a câmera, então "encaixar"/deformar seus vértices não teria efeito visual perceptível coerente com o das outras superfícies.
- Backups em `~/edits/orig/PsxVertexSnapAffine.shader.bak`, `PsxVertexLit.shader.bak`, `PsxIndexed.shader.bak`, `RetailTowerTile.shader.bak`, `RetailTowerTranslucent.shader.bak`, `PostProcessingController.cs.bak`, `TowerGameController.Graphics.cs.bak`. Não testado no Unity Editor — convém abrir o menu de gráficos e comparar visualmente os dois toggles novos, e confirmar que materiais com `PsxVertexLit`/`PsxIndexed`/`RetailTowerTile`/`RetailTowerTranslucent` continuam idênticos quando ambos ficam desligados (0 nas globais).

## Camera e backdrop da torre (zoom e vazio preto embaixo — corrigidos)
- `TowerGameController.Camera.cs`: `_towerCameraDistance` (distância da câmera da torre, antes do zoom do scroll) estava em `8` — jogador relatou que ficava "muito perto"/zoom errado comparado ao original. Aumentado para `10` (tanto o valor padrão no código quanto o override serializado na cena `Assets/AzureDreams/Scenes/ReimaginedDemo.unity`, que tinha seu próprio `_towerCameraDistance: 8` gravado no componente). O zoom por scroll do mouse continua funcionando igual, de 0.55x a 1.8x em torno desse novo valor.
- `TowerGameController.RetailFloorMesh.cs` (backdrop dos andares com layout retail capturado, i.e. `UsesRetailFloorMesh`): dois problemas distintos, ambos reportados pelo usuário com uma imagem do andar atual:
  1. **Vazio preto embaixo**: o backdrop retail (`BuildRetailBackdrop`/`RebuildRetailBackdrop`, tradução de `project_depth_strips_and_quads`) só desenha 14 "tiras" horizontais de textura numa faixa ao redor da altura da câmera — eram as únicas tiras que existiam no jogo original também, mas lá a tela nunca mostrava o vazio porque a tira mais baixa já cobria a área visível na inclinação de câmera usada. Aqui, ao olhar para baixo/perto do chão, dava para ver direto a cor de fundo sólida (preto) por baixo das tiras. Diferente do backdrop dos andares *gerados* (`BuildTowerBackdrop` em `TowerGameController.FloorMesh.cs`), que já tinha uma "bacia" (bowl) fechando o fundo por esse mesmo motivo (comentário original: "the camera sees a closed environment instead of the outside void") — o backdrop retail nunca teve o equivalente. Corrigido adicionando `BuildRetailBackdropFloorCap()`: um disco preto simples, bem abaixo do chão (y = -15, raio = 1.5x o far clip plane da câmera), filho do mesmo transform do backdrop (`_towerBackdrop`, que já recentraliza em X/Z na posição da câmera todo frame via `UpdateRetailBackdrop`). Como ele usa a mesma cor preta do `clearColor`/fade das tiras, fecha o buraco sem criar uma "linha" visível.
  2. **Backdrop não girava**: no código decompilado (`process_circular_segments`/`project_depth_strips_and_quads`, `dungeon/actor/depth_strip_projection_g00337.c`), as 14 tiras só tinham *scroll vertical* de textura (efeito de profundidade/parallax, baseado no `phase`/`BackdropSpeed` de cada andar) — isso já estava implementado e correto em `RebuildRetailBackdrop`. Só que, diferente do backdrop dos andares gerados (que já girava de verdade em Y via `_towerBackdrop.Rotate(...)` em `UpdateTowerBackdropRotation`), o caminho retail (`UpdateRetailBackdrop`) nunca chamava `Rotate` — o cilindro ficava sempre na mesma orientação, só com a textura escorregando verticalmente. Adicionada a mesma rotação em sentido horário (mesma fórmula/velocidade usada no backdrop gerado: `360° × 2px × 30Hz / 32px × 0.02`), escalada pelo `BackdropSpeed` do andar (dobro na arena do Beldo, igual ao scroll vertical) — agora o backdrop retail gira junto com a textura escorrendo, igual ao visual do original.
- Backups em `~/edits/orig/TowerGameController.Camera.cs.bak`, `~/edits/orig/TowerGameController.RetailFloorMesh.cs.bak` e `~/edits/orig/ReimaginedDemo.unity.bak`. Não testado no Unity Editor — em especial, vale conferir ao vivo se o raio/altura do disco preto (`capRadius`/`capY` em `BuildRetailBackdropFloorCap`) cobrem bem o vão em todos os ângulos de câmera, e se a nova distância de câmera (10) está no ponto certo ou precisa de mais ajuste fino.

## Teleportes da casa do Koh nível 1 (corrigido)
- `TowerGameController.KohHome.cs`, array `HutLinks`: o marcador de passagem para o Monster Hut da casa 1 (`HutLinks[0]`) estava com o mesmo valor bruto `(12, 13)` do marcador da porta de saída (`InitialHouseDoor`), apesar do comentário do próprio código dizer que são dois pontos diferentes ("o tapete marrom à esquerda" vs. "o vão da porta preta capturado em (12, 13)"). Como os dois passam por transformações equivalentes (`HomeLayoutPoint`/`HomeLayoutCell`, mesma reflexão `32 - x` para a casa 1) e caem exatamente no mesmo ponto no mundo, os dois gatilhos de teleporte (voltar para a cidade vs. entrar no Monster Hut) disputavam a mesma célula perto da porta — por isso o comportamento quebrado/ambíguo relatado.
- Correção: `HutLinks[0]` passou de `(12, 13)` para `(12.5, 8.5)`. O valor novo vem da malha real capturada (`Interior_01_koh_house_1/geometry.json`): é o único quadro de piso isolado (1×1, altura 0) perto da porta que não faz parte dos pisos grandes do quarto/sala, a poucos passos da porta na mesma parede — compatível com "o tapete à esquerda" do comentário original. A textura exata desse quadrinho (`page_22_clut_29062`) aparece como um "X" de slot não utilizado na página capturada, então a aparência visual do tapete não pôde ser confirmada 100% pela textura; a escolha ficou baseada na geometria (único candidato plausível de piso isolado na região) e na distância seguro dos outros gatilhos (porta e cama).
- Depois da correção, o marcador do hut fica a ~4,5 unidades da porta (antes: 0), bem acima dos raios de toque usados (0,58–1,2), então os dois gatilhos não se sobrepõem mais.
- Backup do arquivo original em `~/edits/orig/TowerGameController.KohHome.cs.bak`. Não testado no Unity Editor.

## Erros de validação de bounds visuais na cidade (library/alley/gym/theater/casino) — falso positivo, corrigido

- Usuário reportou 5 `Debug.LogError` no console ao entrar na cidade: `'library'`, `'alley'`, `'gym'`, `'theater'`, `'casino'` "no longer covers original lot N", vindo de `TownRetailOriginalObjectLayout.ValidateVisualBounds` (chamado em `TowerGameController.CreateConstructionMesh`).
- Investigação: `CreateConstructionMesh` calcula `visualBounds` a partir de `mesh.bounds` (vértices lidos do binário da construção) e compara contra uma tabela fixa em `TownRetailOriginalObjectLayout.Lots`. Essas 5 construções são exatamente as 5 vagas intercambiáveis de 16×14 (`FlexibleConstructionLots` em `TowerGameController.Construction.cs`, slots 4/5/7/28/31) — qualquer uma das 5 pode ocupar qualquer uma das 5 vagas. O `BuildingProject.Bounds` de cada uma (calculado à mão, já inclui beiral/telhado) é **de propósito** menor que o lote genérico de 16×14 inteiro (sobra calçada/margem ao redor do prédio) — não é regressão nenhuma, a malha bate exatamente com o `Bounds` cadastrado de cada prédio.
- Ou seja: o validador estava certo para os 7 prédios de lote fixo (home_1/2, hospital, temple, fountain, circuit, arcade — cada um com vaga dedicada do próprio tamanho), mas não se aplica aos 5 prédios de vaga flexível, cujo "lote" é um terreno genérico maior que a própria construção.
- Corrigido em `TownRetailOriginalObjectLayout.cs`: adicionado `Lot.FlexibleParcel` (bool). Os 5 lotes flexíveis (library, alley, gym, theater, casino) agora marcam `flexibleParcel: true` e `IsContainedBy` pula a checagem de contenção para eles (continuam na tabela só para manter o nome "— retail lot N (x,y)" no `ObjectName`). Os outros 7 continuam validados normalmente.
- Nenhuma mudança de comportamento visual/gameplay — só parou de logar erro falso no console. Backup em `~/edits/orig/TownRetailOriginalObjectLayout.cs.bak`.

## Koh pequeno demais em interiores da cidade (corrigido)

- Usuário relatou (com print, dentro de um interior com piso de madeira/tapete redondo — provavelmente o boliche) que o Koh (personagem vermelho) ficou visivelmente menor que os NPCs ao lado.
- Causa: `ConfigurePlayerView` (`TowerGameController.Movement.cs`) aplicava um `framingScale = InteriorCameraDistance / _townCameraDistance` (7 / 9.5 ≈ 0,737) só no sprite do próprio Koh sempre que `_interior` é verdadeiro — a intenção era compensar a câmera de interior ficar mais perto (o que, por perspectiva, faria tudo parecer maior). Só que **nenhum outro personagem** (`TownCharacterSpriteView`, usado por todos os moradores comuns; `SilverSpriteView`/`RacetrackResidentSpriteView`; `NicoSpriteView`; etc.) tem esse tipo de compensação — eles são desenhados sempre no tamanho autoral, deixando a perspectiva agir livremente. Resultado: só o Koh encolhia ~26% dentro de qualquer prédio, enquanto todo o resto do elenco ficava normal (maior, por estar mais perto da câmera) — exatamente a assimetria do print.
- Mesmo achado já registrado antes na seção "Koh esticado na torre": o jogo retail nunca corrige a escala do sprite por causa de distância/ângulo de câmera, só deixa a perspectiva natural do motor agir.
- Correção: removida a compensação de interior tanto do Koh (`ConfigurePlayerView`, agora sempre passa `framingScale = 1f` pra `KohSpriteView.ConfigurePresentation`) quanto do NPC especial "wookie" (`SpawnStoryResident` em `TowerGameController.StoryActors.cs`, que tinha a mesma fórmula pra bater com a altura do Koh — removida junto, senão os dois saem de sincronia de novo). `KohSpriteView` e `TowerGameController.Camera.cs` continuam com `InteriorCameraDistance`/`_townCameraDistance` normalmente (isso só controla a posição/distância real da câmera, não mudou).
- Auditoria geral de personagens (a pedido do usuário): `pixelsPerUnit` de cada folha de sprite (Koh 48, moradores comuns 48, Nico 30, trajes de piscina 32, vaso decorativo ~28,6) são valores autorais distintos e corretos — cada folha tem resolução nativa diferente e o PPU converte pro tamanho de mundo certo; não é inconsistência, é o esperado. Não achei nenhum outro personagem com escala/framing fora do padrão.
- Backups em `~/edits/orig/TowerGameController.Movement.cs.bak`, `TowerGameController.StoryActors.cs.bak`. Não testado no Unity Editor.

## Inventário: familiares não entravam na contagem "Items X/Y" (corrigido)

- Pedido do usuário: contar os familiares guardados no total mostrado em "Items X/Y" do menu de inventário.
- Em `TowerGameController.Inventory.cs` (`DrawTowerInventory`), o cabeçalho mostrava `itemCount/Inventory.SlotCapacity`, onde `itemCount = count - FamiliarInventoryCount` — ou seja, excluía os familiares da contagem, mesmo os familiares ocupando os mesmos 20 slots compartilhados do inventário (confirmado por `TowerGameController.HomeStorage.cs`, que já soma `_townInventory.TotalItems + FamiliarInventoryCount` contra o mesmo `Inventory.SlotCapacity` ao mostrar o total no depósito). Resultado: com familiares guardados na bolsa, o "Items X/Y" mostrava um X menor que o uso real da bolsa.
- Corrigido: o cabeçalho "Items" agora mostra `count/SlotCapacity` (`count` já é o total itens+familiares, via `VisibleItemCount`). De brinde, a aba "Familiars" (que antes só mostrava o nome, sem número) agora também mostra `FamiliarInventoryCount/SlotCapacity`.
- O botão "Sort" continua usando `itemCount` (só itens) pra decidir se aparece, já que ordenação não reorganiza familiares.
- Backup em `~/edits/orig/TowerGameController.Inventory.cs.bak`. Não testado no Unity Editor.

## Fonte OpenDyslexic em todo o jogo + cores do log (dano vermelho, XP azul)

- Fonte de origem: `opendyslexic/OpenDyslexic-Regular.otf` (pasta fornecida pelo usuário). Importada em `Assets/AzureDreams/Fonts/OpenDyslexic/OpenDyslexic-Regular.otf` com `.meta` novo (`TrueTypeFontImporter`, mesmas configurações dos outros `.ttf` já no projeto: `fontSize 16`, `includeFontData 1` etc.).
- Achado importante: toda a UI do jogo (diálogo, log de combate, menus, inventário, loja, configurações, título, tutorial — tudo que usa `GUILayout`/`GUIStyle`) já passa por um único ponto central: `TowerGameController._windowFont` (campo serializado), aplicado a `_windowSkin` inteiro em `InitialiseWindowSkin`. Esse campo, na cena `ReimaginedDemo.unity`, apontava pro `LiberationSans.ttf` (fonte padrão que vem com o pacote TextMesh Pro — não tinha nenhuma fonte "PSX" de propósito, mesmo havendo duas fontes comunitárias soltas em `Fonts/Community/ADStateDisplay/` (`azure_dreams_dialogue.ttf`, `azure_dreams_menu.ttf`) que não estão referenciadas em lugar nenhum da cena/prefabs — leftovers não usados). Troquei o GUID do `_windowFont` na cena pra apontar pro novo OpenDyslexic — isso sozinho já cobre praticamente 100% do texto do jogo.
- Único lugar fora desse sistema: os rótulos de pagamento da roleta do cassino (`TowerGameController.Casino.cs`, `SetupRouletteRoom`), que usavam um `TextMesh` 3D no mundo com a fonte builtin do Unity (`LegacyRuntime.ttf`). Trocado pra usar o mesmo `_windowFont` (com fallback pra builtin se por algum motivo não estiver setado).
- Não toquei nas duas fontes comunitárias não utilizadas nem no `LiberationSans.ttf` do pacote TextMesh Pro (não é nosso, e nada do projeto usa TMP de verdade).
- **Cores do texto** (pedido do usuário: branco pra diálogo/log, azul pra ganho de XP, vermelho pra dano):
  - Diálogo e log já eram brancos por padrão (`_bodyStyle.normal.textColor = Color.white`, herdado por `_messageStyle`/`_dialogueTextStyle`/`_logLineStyle`) — mantido, nenhuma mudança necessária aí.
  - **Dano**: `TowerGameController.Movement.cs`, novo helper `DamageLogSpan(int damage) => $"<color=#FF5454>{damage}</color>"`, usado nos dois pontos que constroem texto de dano pro log (`RecordTowerHit` — dano de ataque — e `RecordTowerHazard` — dano de armadilha/perigo), tanto em inglês quanto em português. Habilitei `richText = true` explicitamente em `_bodyStyle` (e por herança em `_messageStyle`/`_dialogueTextStyle`/`_logLineStyle`) pra garantir que a tag realmente renderize como cor em vez de aparecer como texto literal. Conferido que o quebra-linha do log (`WrapTowerLogLines`) mede largura via `GUIStyle.CalcSize`, que já ignora tags de rich text corretamente, então a tag não atrapalha a quebra de linha.
  - **Ganho de XP**: o aviso flutuante "+N EXP" (`_experienceNotice`, mostrado só na torre por 2s após subir de nível/ganhar XP) ganhou seu próprio estilo `_experienceNoticeStyle` (cópia de `_bodyStyle` com a cor `TowerStatusColors.Paralysis` — o mesmo azul já usado no jogo pro status de paralisia, reaproveitado pra manter a paleta consistente, em vez de inventar um azul novo).
  - "Etc" do pedido: não inventei mais categorias (cura, level up, item, etc.) sem confirmar — dano e XP são as únicas explicitamente citadas. Se quiser mais categorias coloridas (cura em verde, por exemplo), é só pedir.
- Backups em `~/edits/orig/ReimaginedDemo.unity.bak2`, `TowerGameController.cs.bak`, `TowerGameController.Movement.cs.bak2`, `TowerGameController.Casino.cs.bak`. Não testado no Unity Editor — abrir a cena e checar se a fonte carrega (GUID novo) e se o log/diálogo/menus aparecem com OpenDyslexic, e se um dano em combate mostra o número em vermelho.

## Proporção do Koh inconsistente entre cidade/interiores/torre + respiração no idle (corrigidos)

- **Causa da proporção diferente**: `KohSpriteView.LateUpdate` fazia o sprite do Koh girar só no eixo Y pra acompanhar a câmera (`Quaternion.Euler(0, camera.eulerAngles.y, 0)`) — um billboard "vertical fixo" que NÃO acompanha o pitch da câmera. Um billboard assim sofre achatamento genuíno quanto mais a câmera olha de cima: cidade usa pitch 35°, interior 55°, torre 56,25° — por isso achatava mais dentro de prédios/torre que na cidade. Enquanto isso, **todo NPC e monstro** usa `Rendering.CameraFacingSprite`, que copia a rotação INTEIRA da câmera (`transform.rotation = camera.transform.rotation`) — billboard completo, sem achatamento em nenhum ângulo. Só o Koh estava divergente.
- Corrigido: o billboard do Koh agora usa a rotação completa da câmera (`billboard = camera.transform.rotation`), igual ao `CameraFacingSprite`. Mesma proporção em qualquer pitch de câmera, igual ao resto do elenco. Isso também é coerente com a remoção do `_uprightHeightScale` feita antes (seção "Koh esticado na torre"): sem achatamento nenhum pra compensar, não precisa de nenhuma correção de escala por ângulo — a causa raiz dos dois problemas (esticado antes, achatado agora) sempre foi essa incoerência entre o billboard do Koh e o dos outros personagens.
- **Respiração no idle**: não existe nenhuma folha de sprites de "idle animado" pro Koh (parado ele usa um único frame estático, `cycle.idle`) — o que existia era um `idleBob` que deslocava o sprite inteiro (incluindo os pés) pra cima e para baixo, parecendo flutuar/saltitar, não respirar. Trocado por um leve "stretch" vertical (~2,5%, ritmo lento, `Mathf.Sin` em vez do `1-cos` rápido de antes) aplicado via `transform.localScale.y`, em vez de posição. Como o pivô do sprite do Koh fica perto dos pés (`pivotY` em `CreateRetailBodyFrame`), esticar a escala a partir desse pivô mantém os pés parados no chão e concentra o movimento em quem está mais longe do pivô — peito e cabeça — lendo como respiração em vez de um balanço do corpo inteiro. Só ativa quando ele está mesmo parado (não nadando, comendo, dormindo, paralisado, andando, no ar, carregando, empurrando, atacando ou subindo de nível).
- Backup em `~/edits/orig/KohSpriteView.cs.bak2`. Não testado no Unity Editor.

## Arco da torre ainda bloqueava (causa diferente: pular a conversa do Kewne) + line height da fonte nova (corrigidos)

- **Arco do 1º andar ainda bloqueando**: a correção anterior ("Arco de entrada da torre bloqueando passagem") tratou o caminho normal (cutscene de chegada completa), mas havia um segundo caminho que eu não tinha visto: segurar cancelar durante a conversa inicial do Kewne chama `SkipKewneMeeting()` (`TowerGameController.Tutorial.cs`), que seta `_kewneSkipTransition = true` e chama `EnterTower()` direto. Em `EnterTower` (`TowerGameController.cs`), `BuildTowerFloor`/`BuildManagedTowerFloor` sempre criam a porta do 1º andar fechada (`CreateInnerTowerDoor`), mas a única coisa que abre e depois zera a referência `_innerTowerDoor` é a coroutine `PlayTowerArrival` — que só roda quando `!_kewneSkipTransition`. Resultado: pulando a introdução do Kewne, a porta nascia fechada e **nunca** era aberta nem liberada — bloqueio permanente pro resto da partida, exatamente o print do usuário (arco com cortina vermelha, intransponível).
- Corrigido: em `EnterTower`, quando `_kewneSkipTransition` é verdadeiro (pulando a cutscene de chegada também), a porta é aberta e a referência `_innerTowerDoor` zerada na hora, em vez de só quando a coroutine roda.
- **Line height da fonte OpenDyslexic cortando texto**: achei o ponto concreto de corte — `DrawMessageWindow` (caixa de diálogo/log de combate) usava `const float logLineHeight = 21f`, um valor fixo calibrado pro LiberationSans (fonte antiga, mais compacta) a 15pt, usado como altura de cada linha desenhada com `_logLineStyle`, que tem `TextClipping.Clip` ligado. A OpenDyslexic é visivelmente mais alta (x-height maior, ascendentes/descendentes mais grossos) — a 15pt, a altura real da linha passava de 21px, cortando a base de letras com descendente (g, y, p, j) e deixando linhas quebradas mais coladas do que deveriam.
- Corrigido: `logLineHeight` agora é medido na hora com `_logLineStyle.CalcHeight(new GUIContent("Ag"), 1000f)` (uma string com ascendente e descendente, pra pegar a altura real que a fonte ativa precisa), com piso em 21 (nunca fica menor que o valor antigo). Assim continua funcionando mesmo se a fonte trocar de novo no futuro, sem precisar recalibrar um número mágico toda vez.
- **Observação pra depois**: a tela de salvar/carregar (`TowerGameController.SaveSummary.cs`, `DrawSaveSlotList`/`DrawSaveSlotSummary`) também usa `TextClipping.Clip` com linhas de 18-19px a 13pt (`_saveSlotLabel`) — razão parecida (18/13 ≈ 1,38, igual ao 21/15 que causou o corte no log). Não mexi ainda porque lá as linhas já ficam com um pouco de sobreposição intencional nos Rects (compensada pelo alinhamento vertical centralizado do texto), e mudar a altura sem também reajustar os deslocamentos Y de cada linha podia trocar "corte" por "sobreposição" sem eu conseguir ver o resultado no Editor. Se depois de testar o log/diálogo ainda aparecer corte na tela de save, aviso que é o próximo lugar a olhar.
- Backups em `~/edits/orig/TowerGameController.cs.bak2` (porta) e `~/edits/orig/TowerGameController.cs.bak3` (line height — aplicado por cima do `.bak2`, ambos preservam o estado anterior a cada edição). Não testado no Unity Editor.

## Texto do Inventario ainda cortado apos a correcao da fonte (corrigido)

Problema: mesmo depois do ajuste de `logLineHeight` no log de combate/dialogo,
a tela de Inventario continuava mostrando o topo das letras cortado (ex.:
"Serapim", "Antidoto") nas linhas da lista de itens. Print do usuario:
"AINDA ESTA CORTADO".

Causa raiz: a lista de Inventario (`TowerGameController.Inventory.cs`) desenha
cada linha em um `Rect` de altura FIXA (23f, espacamento 24f), calibrado para
a fonte antiga. A OpenDyslexic tem metricas de ascent/descent maiores que a
fonte antiga para o mesmo `fontSize`, entao o texto de 17pt (`_bodyStyle`)
nao cabia mais dentro da linha de 23px - o topo das letras ficava cortado.
Esse mesmo padrao (fontSize ocupando quase 100% da altura da linha) existia
em varios outros lugares do codigo (loja, tela de saves, titulo, config, HUD
de HP em portugues).

Correcao: em vez de reescrever a geometria de cada tela (o que arriscava
quebrar o numero de linhas visiveis por pagina, paginacao, etc.), reduzi o
`fontSize` de todos os estilos de texto legados que usam largura/altura fixa,
dando margem de respiro para a OpenDyslexic:

- `_bodyStyle` (texto padrao, usado no Inventario): 17 -> 15
- `_messageStyle` (dialogo/log): 15 -> 13
- `_shopDialogueStyle` (loja do monstro): 15 -> 13
- `_saveSlotLabel`/`_saveSlotHeading` (tela de save): 13 -> 12
- `_settingsHeadingStyle` (titulo das configuracoes): 17 -> 15
- `_dialogueSkipStyle` (aviso de pular dialogo): 14 -> 12
- `_portugueseHpStyle` (HUD de HP em portugues): 14 -> 12
- `_titleOptionStyle` (menu do titulo, `Title.cs`): antes usava
  `fontSize = rowHeight` (ocupando 100% da altura da linha, sem margem
  nenhuma); agora usa `fontSize = rowHeight * 0.78f`, deixando ~22% de
  espaco livre para o ascent/descent da fonte.

Como `InventoryNameStyle()` deriva de `_bodyStyle` sem sobrescrever o
`fontSize`, a correcao cobre diretamente a lista de itens e familiares do
Inventario, alem de proteger preventivamente as outras telas que usam o
mesmo padrao de Rect de altura fixa.

Arquivos alterados: `TowerGameController.cs`, `TowerGameController.MonsterShop.cs`,
`TowerGameController.SaveSummary.cs`, `TowerGameController.Settings.cs`,
`TowerGameController.Tutorial.cs`, `TowerGameController.RetailArt.cs`,
`TowerGameController.Title.cs`.

## Botao "Continue" trocado por icone de canto de pagina (no estilo do original)

Pedido: nas caixas de dialogo onde a unica opcao e "Continue"/"Continuar" (fala
de NPC/historia sendo apenas confirmada, sem escolha real), trocar a barra
inteira de botao por um simbolo pequeno no canto inferior direito, como uma
pagina de livro sendo levantada - igual existe no jogo original.

Causa do visual antigo: toda fala de historia de uma linha so (`StoryTalk` em
`TowerGameController.TownStories.cs`) sempre passa por `StoryAsk` com uma
unica escolha rotulada "Continue"/"Continuar". Essa escolha unica caia no mesmo
caminho de `DrawStoryChoices`, que desenha uma barra de botao full-width
(`DrawInventoryButton`) reservando uma linha inteira de altura no painel -
dai o retangulo azul "Continue" do print.

Correcao (`TowerGameController.cs`, metodo `DrawMessageWindow`): adicionada
a flag `singleContinueChoice` (verdadeira quando ha exatamente 1 escolha de
historia com o rotulo "Continue"/"Continuar"). Quando verdadeira:
- `choicesHeight` fica 0 (nao reserva mais a linha do botao no painel);
- o indicador de texto "  ›" (ja usado para dialogo simples sem escolha) fica
  suprimido para nao duplicar com o novo icone;
- em vez de `DrawStoryChoices`, chama o novo `DrawContinuePrompt(panel)`.

`DrawContinuePrompt` desenha um icone pequeno (20x20) ancorado no canto
inferior direito do proprio painel de dialogo, com uma leve animacao de
"respiracao" vertical (seno, mesma tecnica ja usada na animacao idle do Koh)
simulando a pagina sendo levantada. O icone e gerado em runtime por
`BuildPageCornerIcon()` (textura 28x28 procedural, sem precisar de asset
importado): um triangulo no canto representando a dobra da pagina, com tom
pergaminho no meio, uma borda clara na diagonal (brilho da aba levantada) e
uma sombra no bico bem no canto (vinco da dobra). O painel inteiro continua
clicavel (`GUI.Button` invisivel sobre o `panel`) chamando
`PickStoryChoice(0)`, entao clicar em qualquer lugar da caixa tambem avanca -
alem do botao de interagir do teclado/controle, que ja funcionava antes sem
precisar do botao desenhado (`HandleTownStory` ja despachava
`PickStoryChoice(_storyChoice)` direto no `_interact.WasPressedThisFrame()`).

Esse caminho so se aplica ao caso de escolha UNICA chamada "Continue"; dialogos
com 2+ opcoes reais (sim/nao, multiplas respostas de historia, escolhas de
visitante etc.) continuam desenhando os botoes normalmente.

Arquivo alterado: `TowerGameController.cs` (metodo `DrawMessageWindow` +
novos metodos `DrawContinuePrompt` e `BuildPageCornerIcon`).

## Arcos do primeiro andar ainda bloqueando Koh (causa raiz real: coroutine abortada deixava a porta travada)

Pedido: "ainda tem arcos no primeiro andar que nao deixam koh passar. revise
todos os arcos" - apos a correcao anterior (caminho de pular a conversa do
Kewne), o problema continuava aparecendo.

Investigacao: no jogo so existe UM objeto de porta jogavel no andar (campo
unico `_innerTowerDoor` em `TowerGameController.Entrance.cs`) - todos os
outros arcos visiveis no andar sao so decoracao do gerador de dungeon
(`RetailTowerFloor`/`Doorway()`, fiel ao original), sem logica de
bloqueio propria. Entao "varios arcos travando" na pratica sempre volta a
esse mesmo mecanismo de bloqueio da porta de entrada do andar 1
(`CrossesClosedTowerDoor`), so que podendo travar em ocasioes diferentes.

Causa raiz encontrada: `CrossesClosedTowerDoor` bloqueia o andar inteiro
enquanto o campo `_innerTowerDoor` apontar pra qualquer porta, nao importa
se ela esta visualmente aberta ou fechada - o `TownGateDoor` nao guardava
nenhum estado de "o quanto esta aberta", so a rotacao visual das folhas. A
limpeza desse campo (`_innerTowerDoor = null`) so acontecia no FINAL da
corrotina `PlayTowerArrival()` (a caminhada de chegada). Mas o loop dessa
corrotina tinha uma guarda `if (!_towerArrivalPlaying || !actor || !door)
yield break;` logo apos o `for`: se a sequencia fosse interrompida no meio
(por exemplo via `StopTowerEntrance()`, ou o ator/porta sendo destruidos no
meio da animacao) esse `yield break` pulava DIRETO por cima da limpeza -
a porta ficava fisicamente meio aberta/fechada e o `_innerTowerDoor`
continuava apontando pra ela, bloqueando aquele par de tiles para sempre
pelo resto do andar (tanto para Koh quanto para monstros).

Correcao (duas camadas, pra nao depender so de lembrar de limpar a
referencia em cada caminho novo que aparecer no futuro):

1. `TowerGameController.Entrance.cs`, `PlayTowerArrival()`: trocada a guarda
   `yield break` por limpeza incondicional apos o loop - `if (door) {
   door.SetOpen(0f); ... }`, `if (actor) { ... }`, `_innerTowerDoor = null`
   sempre executam, nao importa como o loop terminou.
2. `TownGateDoor.cs`: adicionada a propriedade `public float OpenAmount`,
   atualizada dentro de `SetOpen`. `CrossesClosedTowerDoor` agora tambem
   checa `_innerTowerDoor.OpenAmount >= 0.98f` alem da referencia existir -
   assim, mesmo que uma referencia fique esquecida em algum caminho futuro,
   uma porta realmente aberta nunca mais bloqueia o andar. As duas camadas
   sao independentes: so uma delas falhar nao trava mais o jogo.

Arquivos alterados: `TowerGameController.Entrance.cs`, `TownGateDoor.cs`.

## Habilidades especiais e traits passivos dos monstros (parcial)

Pedido: implementar habilidades especiais (ex: Dragon ingerir metal, Manoeva
copiar um alvo) e traits passivos (ex: narcolepsia do Naplass, resistencia a
sono do Dreamin repassada a Koh) dos monstros, usando o decomp do jogo
original como referencia.

O que foi implementado:

1. **Narcolepsia do Naplass**: a cada turno em que o Naplass esta ciente de
   Koh, ha 1 chance em 32 de ele cochilar sozinho por 4 turnos (igual ao
   original, ver `start_naplass_status_action.c` no decomp). Isso usa o
   mesmo gate generico de imunidade a status (`Status()`), entao se o
   Naplass algum dia ganhar um talento de Sleep-proof (por fusao, por
   exemplo), a narcolepsia deixa de valer automaticamente. Essa habilidade
   e involuntaria, por isso foi deliberadamente mantida FORA do sistema
   `HasSpeciesCommand`/menu de comando da coleira (que e para habilidades
   que o jogador pode mandar um familiar domesticado usar, como Mergulhar
   ou Criar Pedra) - um Naplass domesticado nao ganha um comando manual
   "dormir" no menu, ele continua cochilando por conta propria.
   Novo: `NaplassNarcolepsy()`, `HasInvoluntarySpeciesAction()` em
   `TowerGameController.SpeciesActions.cs`; ponto de disparo ajustado em
   `TowerGameController.Movement.cs`.

2. **Resistencia a sono do Dreamin repassada a Koh**: enquanto o Dreamin
   estiver fora da bolsa e acompanhando Koh ativamente (nao guardado), o
   talento de Sleep-proof do Dreamin tambem protege Koh contra ser
   adormecido - imitando o traco "resistencia emprestada pelo familiar
   ativo" do jogo original. A implementacao e generica: qualquer talento de
   imunidade a status que um familiar ativo tenha (Sleep-proof,
   Confusion-proof, Blind-proof, Paralysis-proof, Poison-proof,
   Magic-Bind-proof, Brainwash-proof) passa a proteger Koh tambem, nao so
   o sono do Dreamin especificamente. Essa uniao foi restrita de proposito
   ao unico ponto onde o jogo decide "esse status pega ou nao" (dentro de
   `Status()`), e nao ao `HasTalent()` em geral, para nao vazar talentos de
   atributo do familiar (Quick, HP Increased, Growth Promoted etc.) para
   Koh - so resistencias a status sao compartilhadas.
   Novo: `HasActiveFamiliarImmunity()` em
   `TowerGameController.ItemEffects.cs`.

O que **nao** foi implementado nesta passada, e por que:

- **Dragon ingerir metal**: o JSON `unit_progression.json` ja tem o campo
  `likesMetal` por unidade, mas o struct `UnitGrowth` em
  `TowerGameController.Experience.cs` ainda nao deserializa esse campo (so
  le `likesPitas`/`likesBigPitas`), e nao existe nenhum caso de
  Metal/Ovo/Vegetal/Carne em `ApplyInventoryEffect`
  (`TowerGameController.ItemEffects.cs`) - so Herb/Fruit/Seed/Scroll/
  Bell/Glasses/Loupe/Ball/Crystal. Alem disso, nao foi possivel confirmar
  se `ItemSystem.Kind` (dentro da DLL fechada `AzureDreams.Core.dll`) tem
  de fato um membro `Metal` - essa DLL e pre-compilada e fechada, e este
  ambiente nao tem nenhuma ferramenta de reflexao/decompilacao .NET para
  verificar com certeza (so o utilitario `strings`, que e inconclusivo
  para confirmar membros de enum). Arriscar uma referencia a um membro de
  enum que pode nao existir quebraria a compilacao sem nenhuma forma de
  detectar isso aqui. Fica como proximo passo, idealmente confirmando no
  Unity Editor se `ItemSystem.Kind.Metal` existe antes de implementar.

- **Manoeva "copiar um alvo"**: ja esta implementado em
  `TowerGameController.SpeciesActions.cs`
  (`QueueManoevaSplit`/`ResolveManoevaClones`), mas o mecanismo real (confirmado
  no decomp, `copy_linked_position_and_check_status.c`) e o Manoeva se
  clonar/dividir quando leva dano - nao copiar atributos de um alvo. Nenhuma
  mudanca foi necessaria.

- **Demais ~19 especies com IA unica no jogo original** (conforme o
  dispatcher `select_creature_action_and_target.c` do decomp): Baloon,
  Troll, Golem, Tyrant, Weadog, Garuda, Killer, Stealth, Zu, Mandara,
  Picket, Viper, Blume, Saber/Snowman, Noise, Cyclone, Pulunpa, e a
  habilidade ATIVA do Dreamin de adormecer um alvo adjacente (separada do
  seu trait passivo de Sleep-proof, que ja existia no JSON e agora tambem e
  repassado a Koh). Nenhuma delas foi portada ainda - ficam como escopo de
  uma proxima passada, caso o usuario queira.

Arquivos alterados: `TowerGameController.SpeciesActions.cs`,
`TowerGameController.Movement.cs`, `TowerGameController.ItemEffects.cs`.

---

## Sessao: IA de monstros - Garuda, Nyuel, Dragao, ordem de turno, Manoeva e ~6 especies novas

**Correcao importante sobre o Manoeva**: a nota da passada anterior dizia
que o Manoeva se clona/divide ao receber dano
(`QueueManoevaSplit`/`ResolveManoevaClones`), baseada no arquivo do decomp
`copy_linked_position_and_check_status.c`. Ao reler esse arquivo com mais
calma nesta passada, ficou claro que ele e so um helper de baixo nivel de
copia de posicao/sprite para uma cadeia de entidades ligadas (renderizacao),
nao evidencia de um mecanismo de "clonar ao levar dano". A habilidade real
do Manoeva, confirmada em `select_creature_action_and_target.c` (label
`check_forward_target`), e **disfarce**: ele mira a celula na sua frente e,
se houver um monstro elegivel ali, copia-o (nunca copia outro Manoeva); se
nao houver monstro mas houver item no chao, copia o item. O codigo antigo de
clonagem foi removido e substituido pelo disfarce de verdade (detalhes
abaixo). Isso tambem corrige a ressalva anterior "Nenhuma mudanca foi
necessaria" sobre o Manoeva - mudou tudo.

1. **Ordem de turno dos monstros**: os monstros decidiam seu alvo/direcao
   usando `_playerCell` (posicao de Koh ANTES de ele se mover neste turno),
   mesmo que `ResolveTurn` (fechado, da DLL) aplique o movimento de Koh com
   prioridade mais alta. Isso fazia a IA reagir a posicao antiga de Koh, um
   turno "atrasada". Agora o alvo/linha de visao dos monstros usa
   `kohActedCell` (= `destination`, a celula onde Koh vai efetivamente
   ficar neste turno), como se os turnos fossem sequenciais. O check de
   ocupacao fisica usado para validar o ataque aleatorio de um monstro
   confuso continua usando `_playerCell` de verdade (isso nao e decisao de
   IA, e validacao de ocupacao).
   Alterado: `TowerGameController.Movement.cs` (`CommitTowerTurn`).

2. **Abduct do Garuda**: 1 chance em 16 por turno de levantar um familiar
   adjacente (vermelho ou azul - nunca Koh, por construcao: so varre os
   dois slots de familiar, igual ao decomp) e teleporta-lo para uma celula
   aberta aleatoria do andar, reaproveitando o mesmo teletransporte das
   armadilhas de warp (`WarpTrapActor`). Garuda entra em
   `HasInvoluntarySpeciesAction` (junto com o Naplass) para nunca aparecer
   como comando manual no menu da coleira.
   Novo: `TryGarudaAbduct()` em `TowerGameController.SpeciesActions.cs`.

3. **Nyuel recupera MP com qualquer erva**: antes so curava MP com Pita
   Fruit (como qualquer outra especie); agora, ao comer QUALQUER erva
   (`ApplyHerb`), o Nyuel recupera MP total, independente do tipo.
   Alterado: `ApplyHerb()` em `TowerGameController.ItemEffects.cs`.

4. **Dragao come metal**: o campo `likesMetal` ja existia no JSON
   `unit_progression.json` mas nao era lido (`UnitGrowth` nao tinha o
   campo), e nao existia nenhuma logica de "item e metal". Corrigido:
   `UnitGrowth` ganhou o campo `likesMetal`; `ApplyInventoryEffect` ganhou
   um caso para itens de metal (`IsMetalItem`: todas as espadas e todos os
   escudos exceto Wood/Leather/Mirror/Diamond, ids confirmados no catalogo
   `Resources/Town/Retail/inventory_text.json`) que recupera MP do monstro
   de acordo com `likesMetal`, igual ao padrao ja usado para
   likesPitas/likesBigPitas. Confirmado via a ferramenta de reflexao .NET
   (item 6) que `ItemSystem.Kind` NAO tem um membro `Metal` - por isso a
   deteccao e por `Kind == Sword || (Kind == Shield && subtipo nao excluido)`
   em vez de um enum dedicado.
   Alterado: `TowerGameController.Experience.cs` (`UnitGrowth`),
   `TowerGameController.ItemEffects.cs` (`IsMetalItem`, `ApplyMetal`).

5. **Ferramenta de reflexao .NET**: como pedido, foi instalado um leitor de
   metadados .NET (ECMA-335) do zero em Python puro (sem rede, sem sudo,
   sem dependencias - nenhuma das tres formas usuais de instalar uma
   ferramenta de reflexao funcionou neste ambiente). Fica em
   `~/tools/dotnet_reflect.py` na maquina onde o Unity roda (fora do
   repositorio do jogo). Uso: `python3 dotnet_reflect.py <dll> list-types`,
   `... type NomeDoTipo` (lista campos, incluindo valores de enum) ou
   `... find trecho` (busca por nome). Foi usado para confirmar os valores
   de `ItemSystem.Kind` (item 4) e de `MonsterSpecies` (itens 6-7).

6. **Disfarce do Manoeva** (ver correcao no topo desta secao): a partir do
   andar 16 (ou na segunda torre - `ManoevaCanDisguise`, limiar escolhido
   por nao haver esse dado exato extraido; andares 5-19 do Manoeva ficam
   sem a habilidade, 27-30 sempre tem por estarem na segunda torre e acima
   do andar 16) o Manoeva mira a celula na frente dele: se houver outro
   monstro (nao outro Manoeva), copia-o; senao, se houver item no chao,
   copia o item. Enquanto disfarçado ele fica parado (nao se move), mas
   continua atacando se um alvo chegar adjacente. Atacar ou receber
   qualquer dano desfaz o disfarce (ganchado tanto no dano calculado contra
   monstros quanto contra o familiar/aliado azul, em
   `TowerGameController.ItemEffects.cs`). Enquanto disfarçado, nenhum outro
   monstro vai escolher esse Manoeva como alvo (exclusao em
   `targetFamiliar`/`targetBlue`). Familiares (vermelho e azul) tambem
   podem se disfarcar automaticamente pela mesma regra; um familiar
   disfarcado de ITEM nao pode se mover (familiar disfarcado de monstro
   continua se movendo normalmente, conforme pedido), e o jogador pode
   mandar o familiar voltar a forma original a qualquer momento pelo novo
   comando "Forma Original" no menu da coleira (`ManualOrder.Species`).
   Novo: `_manoevaDisguised`, `ManoevaCanDisguise`, `TryManoevaDisguise()`,
   `RevertManoevaDisguise()` em `TowerGameController.SpeciesActions.cs`;
   pontos de disparo/revert/bloqueio de movimento em
   `TowerGameController.Movement.cs`; comando manual em
   `TowerGameController.InventoryMenu.cs`. Removido:
   `QueueManoevaSplit`/`ResolveManoevaClones`/`_manoevaCopies`/
   `_manoevaCloneCandidates` (mecanismo antigo, baseado no entendimento
   errado do decomp).

7. **~6 das ~19 especies com IA propria que faltavam**: ao investigar o
   dispatcher `select_creature_action_and_target.c` do decomp, descobri que
   quase toda especie ja tem um `hiddenSpellId` configurado em
   `unit_progression.json`, e o sistema generico de magia de monstro
   (`PrepareMonsterSpell`) ja usa esse spell automaticamente a distancia -
   ou seja, Golem (paralisia a distancia), Stealth (cegueira a distancia),
   Tyrant (dano a distancia), Killer (dano a distancia), Noise e Dreamin
   (sono a distancia - a habilidade ATIVA do Dreamin, separada do trait
   passivo de Sleep-proof) e Baloon (dano a distancia) **ja funcionavam**
   sem nenhuma mudanca, so com dados que ja estavam no JSON. O que de fato
   faltava eram habilidades de contato que o sistema generico de magia nao
   cobre (ele so cobre ataque a distancia):
   - **Troll**: ataca a distancia (até 10 celulas) arremessando uma arma
     quando alinhado em linha/coluna/diagonal e com linha de visao livre -
     mesma resolucao de dano do ataque normal, só que a mais longe (Troll é
     excluído de propósito do sistema generico de magia, então precisava de
     caminho próprio).
   - **Zu e Cyclone**: paralisam no ataque corpo a corpo.
   - **Blume**: lavagem cerebral (Brainwash) no ataque corpo a corpo.
   - **Viper**: envenena no ataque corpo a corpo (o decomp mostra o Viper
     perseguindo itens no chao antes de atacar; simplifiquei para só o
     veneno no contato, que é o comportamento mais conhecido/documentado
     do monstro no jogo original, e deixei a perseguição de itens de fora).
   - **Weadog**: dreno de MP (status MP_DRAIN) no ataque corpo a corpo, em
     vez do dano normal (no decomp ele mira o jogador quando um aliado está
     com pouco MP; simplifiquei para aplicar sempre que ataca, sem checar o
     MP do aliado).
   Todas essas cinco (Zu/Cyclone/Blume/Viper/Weadog) substituem o dano do
   ataque por um status, no mesmo padrão já usado para a confusão do
   Mandara (`TryMandaraSpin`) - ataque corpo a corpo "vira" a habilidade em
   vez de causar dano normal naquele turno.
   Novo: `trollRangedAttack` (extensao do bool `attack`) e
   `TryStatusOnAttack()` em `TowerGameController.Movement.cs`.

O que **ainda nao** foi implementado, e por que:

- **Saber/Snowman**: no decomp a habilidade deles e atacar/destruir
  construcoes adjacentes (parede de fogo/gelo), nao uma acao contra Koh ou
  familiares - não tem um equivalente direto nos sistemas já existentes
  (dano, status, teleporte) e exigiria uma logica nova de interagir com os
  obstaculos do Volcano/Glacier. Fica pendente.
- **Pulunpa**: o `hiddenSpellId` configurado (26) nao gera nem dano nem
  status pelo sistema generico (`DirectSpellPower`/`DirectSpellStatus`
  retornam 0 para essa familia de magia), e o decomp mostra uma condicao
  bem especifica (um contador interno == 0 e o vizinho tocado tem que ser
  exatamente o aliado principal) que nao da pra mapear com confianca para
  os sistemas atuais sem arriscar inventar um efeito que nao existe no
  jogo original. Fica pendente.
- **Picket**: ja persegue/ataca normalmente pela IA generica de
  movimento, mas a habilidade especial dele no decomp e uma maquina de
  estados mais complexa (persegue vs. foge vs. "enrosca" perto de um
  aliado especifico) que nao mapeei com seguranca para um efeito concreto.
  Fica pendente.
- **Killer**: o ataque a distancia generico (via `hiddenSpellId`) ja
  funciona, mas o decomp mostra que ele liga/desliga uma flag interna de
  "emboscada" que provavelmente da bonus de critico quando ataca sem ter
  sido notado - não achei um gancho claro e seguro no sistema de combate
  atual para essa nuance sem arriscar alterar as chances de critico de
  todo mundo por engano. Fica pendente.

Como em toda esta sessao, nada foi compilado/testado no Editor (sem Unity
disponivel aqui) - as mudancas foram verificadas por leitura cuidadosa e
checagem de balanceamento de chaves, nao por compilacao real.

Arquivos alterados nesta secao: `TowerGameController.Movement.cs`,
`TowerGameController.SpeciesActions.cs`, `TowerGameController.ItemEffects.cs`,
`TowerGameController.Experience.cs`, `TowerGameController.InventoryMenu.cs`.

## Verificacao dos calculos de combate contra o jogo original (2026-11-18)

Pedido do usuario: confirmar se os calculos de combate (dano fisico, dano de
magia, defesa, critico, afinidade elemental) estao iguais ao jogo original,
com a excecao explicita do "evade" (esquiva), que estava quebrado no
original e foi corrigido de proposito - essa correcao deve ser mantida.

### Onde o calculo real mora

A formula de combate nao esta no projeto Unity (`Scripts/`) - ela vive no
projeto de biblioteca `AzureDreams/AzureDreams.Core/Combat.cs` (compilado
para `AzureDreams.Core.dll`, referenciado como plugin pela Unity). Esse
arquivo ja e, ele mesmo, uma traducao comentada linha a linha da funcao do
decomp `resolve_attack_damage_and_effects`
(`azure-dreams-decomp-master/src/dungeon/effect/screen/change.c`, definicao
na linha 271) e de `prepare_directional_attack` (mesmo arquivo, linha 626).

### O que foi conferido e bate exatamente com o original

- **Afinidade elemental fisica** (`Elements.AffinityPhysical` /
  `ProtectingStatusId`): o ciclo Fogo -> Vento (+1) -> Agua (+1) -> Fogo
  (+1), com -2 para o elemento desfavoravel, e os status que anulam 1/4 do
  ataque (`WATER_PROTECT` contra fogo, `WIND_PROTECT` contra agua,
  `FIRE_PROTECT` contra vento) batem bit a bit com os tres blocos
  `if (attack_elements & 1/2/4)` do decomp.
- **Modificador de altura** (`Combat.HeightModifier`): -1 se o atacante
  esta 32+ unidades acima do alvo, +1 se esta 32+ unidades abaixo, 0 caso
  contrario - igual ao decomp (`height_diff >= 0x20` / `< -0x1F`).
- **Escala do poder de ataque**: `a += (a * modifier) >> 3;` seguido do
  bonus de "slots ocupados" `a += (a >> 3) * occupiedSlots;` reproduz
  exatamente as duas linhas equivalentes do decomp
  (`element_product >> 3` somado ao valor original, depois o bonus por
  `count_occupied_entity_slots`).
- **Defesa efetiva**: defesa + bonus de equipamento, reduzida a metade com
  status de Sapo (`FROG`), minimo 1 - mesma logica do decomp (so difere no
  detalhe de implementacao de como o "zero" e tratado, sem efeito de
  jogabilidade).
- **Dano final e critico**: `delta = (defesa - poder) / 2`, e se for
  critico `delta = delta + delta/2` (ou seja, 1.5x), com o dano minimo
  forcado para 1 se o resultado nao for negativo - bate exatamente com o
  bloco `half_delta`/`quarter_delta` do decomp, incluindo a logica de
  "critico multiplica por 1.5".
- **Rolagem de critico**: limiar de `Luck/2` (se com status de raiva) ou
  `Luck/6` (os bits exatos `>>1` / `>>6`), comparado contra um numero
  aleatorio de 0-127 - identico ao decomp.
- **Rolagem de acerto (accuracy)**: valor base do atacante (`unk_84`) mais
  um bonus proporcional a sorte (`Luck`), reduzido a metade se o alvo for o
  jogador com um escudo do subtipo 2 - identico ao decomp, incluindo o caso
  especifico do escudo.

### O "evade" (esquiva): confirmado que o bug documentado e a correcao batem com o pedido

Rastreei o fluxo completo: `prepare_directional_attack` liga uma flag
(`0x4000000` em `flags1C` do atacante) assim que encontra o alvo, e so
chega a limpar essa flag se o ataque for considerado "conectado". A funcao
de dano (`resolve_attack_damage_and_effects`) checa essa mesma flag no
inicio e, se ela ainda estiver ligada, mostra o popup de erro (-1) e sai
sem aplicar dano nenhum - ou seja, e essa flag que decide "acertou" vs
"errou", nao o valor de retorno das funcoes (os dois lugares que chamam
`prepare_directional_attack` - `begin_actor_attack.c` e
`begin_front_tile_attack.c` - ignoram completamente o retorno).

O decomp tem, dentro da propria funcao, um comentario dos autores do
projeto de decompilacao citando um bug documentado pela comunidade
(adrando.com/guide/bugs.html): a rolagem de esquiva por sorte/luck do alvo
so e executada se o alvo estiver incapacitado (dormindo, paralisado, cego
ou sem MP) - um alvo consciente nunca tem chance de esquivar, so o
"accuracy" do atacante conta. E pior: mesmo para alvos incapacitados, essa
rolagem usa um campo (`unk_70`) que fica zerado, ou seja, na pratica nunca
funciona de verdade nem ali.

A correcao ja presente em `Combat.PhysicalDodgeRoll` resolve exatamente
isso: todo monstro consciente (nao incapacitado, especie valida) agora
ganha uma chance real de esquiva proporcional a sua Sorte (1% para cada 8
pontos de Luck, minimo 1% se Luck > 0), aplicada DEPOIS da rolagem de
acerto original do atacante - ou seja, a esquiva original (quebrada,
praticamente inexistente) foi substituida por uma mecanica que de fato
funciona, sem alterar nada da rolagem de acerto do atacante. Confirmei que
essa correcao esta intacta e nao foi revertida.

### Nao verificado nesta passada

O dano de magia (`Combat.ResolveSpellDamage`) ja tem comentarios
detalhados no codigo citando a formula (afinidade -1 por elemento
desfavoravel, bonus padrao de `min(4*nivel, 99)` quando vem `0xFF`), mas eu
nao localizei e nao li a funcao equivalente no decomp nesta sessao para
confirmar linha a linha (o dano fisico tomou a maior parte do tempo
disponivel). Se quiser, posso fazer essa segunda verificacao numa proxima
leva.

**Conclusao**: os calculos de combate fisico (dano, defesa, critico,
afinidade elemental, altura, rolagem de acerto) batem exatamente com o
jogo original. A esquiva (evade) continua corrigida como pedido - nao foi,
e nao deve ser, revertida para o comportamento quebrado original.

## Habilidades especiais de monstros - Viper, Weadog, Manoeva, Picket, Atrocious e dieta do Dragao (2026-11-18)

Implementadas seis mecanicas pedidas na mesma leva, todas em
`TowerGameController.ItemEffects.cs`, `TowerGameController.Movement.cs` e
`TowerGameController.SpeciesActions.cs`:

### 1. Atrocious (talento do Killer): +10% de critico fixo

Antes, o talento Atrocious (`AtrociousTalent`) setava a flag `ActorFlag.ANGRY`
no atacante, o que alterava indiretamente (e de forma imprevisivel) a formula
base de chance de critico, com efeitos colaterais da flag ANGRY em outros
lugares do jogo. Troquei por um bonus direto e previsivel, reaproveitando o
mesmo mecanismo aditivo usado pelas espadas (`DarkSword=+30`,
`SeraphimSword`/`Keepsake=+20`, etc.):

```csharp
// Atrocious talent (Killer): +10% de critico fixo, independente da arma.
if (HasTalent(actor, AtrociousTalent)) critAdjustment += 10;
```

Em `TowerGameController.ItemEffects.cs`, dentro do bloco de calculo de
`critAdjustment`.

### 2. Picket: habilidade Quick (Haste) - duas acoes por turno

`MovementSpeedTurns` ja controlava quantos "passos extra" um ator ganha por
turno via status `StatusId.SPEED` (usado por armadilhas de velocidade etc.).
Dei ao Picket esse bonus permanente e inato, mas sem sobrepor um status
explicito (por exemplo, uma armadilha de Slow) que porventura o afete:

```csharp
private static int MovementSpeedTurns(CoreActor actor)
{
    if (actor == null) return 0;
    for (int i = 0; i < 4; i++)
        if (actor.StatusId(i) == StatusId.SPEED) return actor.StatusValue(i);
    // Habilidade inata do Picket ('Quick'/Haste - duas acoes por turno): sempre
    // hasteado quando nao ha um status de Speed explicito (ex: armadilha de Slow)
    // sobrepondo o valor acima.
    if (actor.Species == (byte)MonsterSpecies.PICKET) return 2;
    return 0;
}
```

Em `TowerGameController.Movement.cs`.

### 3. Dragao (e qualquer especie com `likesMetal > 0`) come moedas e sinos

A mecanica de "comer metal" (`IsMetalItem`/`ApplyMetal`) ja existia para
espadas, escudos etc. Estendi para moedas de cobre/prata/ouro (`ItemKind.Coin`)
e todos os sinos (`ItemKind.Bell`: Sagrado, Malicioso, Familiar).

Problema encontrado: o branch de `ItemKind.Bell` em `ApplyInventoryEffect` ja
capturava incondicionalmente qualquer sino ANTES de chegar no catch-all do
`IsMetalItem`, tornando a extensao morta para sinos. Corrigido adicionando uma
excecao a esse branch, para que sinos dados a uma criatura que come metal
caiam no branch de comer metal, preservando o uso normal do sino pelo jogador
ou por aliados que nao comem metal:

```csharp
else if (item.Kind == ItemKind.Bell &&
    !(target != _playerActor && (UnitProfile(target.Species)?.likesMetal ?? 0) > 0))
{
    PlayRetailSound(RetailSfx.Spell);
    ApplyBell(item.Subtype);
}
```

Em `TowerGameController.ItemEffects.cs` (dentro de `ApplyInventoryEffect`).

### 4. Viper: "come" (carrega) ovos do chao, devolve ao ser derrotada

Confirmado no decomp (`update_viper_item_grab.c`): a Viper detecta um ovo
(`ItemKind.Egg`) numa celula adjacente, "engole" (remove do chao) e gasta 1 MP.
O decomp nao mostrava logica de carregar persistentemente nem de devolver o
ovo ao morrer - isso foi implementado por instrucao explicita do usuario.

- Novo dicionario `_viperCarriedEgg` (`ActorRecord -> DungeonItemEntry`) em
  `TowerGameController.SpeciesActions.cs`, limpo em `ResetSpeciesActions()`.
- Novo metodo `TryViperGrabEgg(actor, cell)`: procura um ovo numa celula
  vizinha (via `BellSteps`), remove do chao com `_towerItemTraps.TakeItem`,
  guarda no dicionario.
- Novo case na IA de especies (`TryEnemySpeciesAction`): Viper tenta pegar um
  ovo proximo (1/8 de chance por turno) se ainda nao estiver carregando um.
- Em `TowerGameController.Movement.cs`, no loop de derrota de criaturas: se a
  Viper derrotada estava carregando um ovo, ele e devolvido ao chao via
  `DropTowerReward` (mesma funcao usada para o Medalhao da Agua).

### 5. Weadog: dano fisico normal E dreno de MP ao mesmo tempo

Correcao de uma mecanica errada: o Weadog estava no mesmo padrao de
Zu/Blume/Viper em `TryStatusOnAttack`, onde o status SUBSTITUI o dano normal
(1 em 4 rolagens). O usuario confirmou que o Weadog deve causar dano normal E
aplicar o dreno de MP no MESMO golpe, nao um ou outro.

- Removido o `case MonsterSpecies.WEADOG` de `TryStatusOnAttack`.
- Adicionada, dentro do bloco de ataque corpo-a-corpo normal (apos
  `RecordTowerHit`), uma chance separada (1 em 4, mesma frequencia do padrao
  antigo) de enfileirar `StatusId.MP_DRAIN` em `_pendingMonsterStatuses`,
  SEM pular o dano normal:

```csharp
// Weadog drena MP no mesmo golpe que causa dano normal (nao substitui o
// dano, diferente de Zu/Blume/Viper - ver TryStatusOnAttack).
if (cs.Actor.Species == (byte)MonsterSpecies.WEADOG && RollSpawnRange(4) == 0)
    _pendingMonsterStatuses.Add((cs.Actor, target, targetCell, StatusId.MP_DRAIN, false));
```

Em `TowerGameController.Movement.cs`.

### 6. Manoeva: restaurada a habilidade de se multiplicar (alem de copiar forma)

**Correcao importante**: numa sessao anterior eu havia removido a habilidade
do Manoeva de se multiplicar ao ser atingido, por entender (erroneamente) que
era uma mecanica incorreta, substituindo-a pela habilidade de copiar forma
(disguise). O usuario confirmou que SAO DUAS habilidades distintas e que a
remocao foi um erro - as duas devem coexistir.

Investiguei o decomp inteiro da pasta `manoeva/` (`spawn_manoeva.c`,
`spawn_manoeva_from_record.c`, `update_actor_target_effect_action.c`,
`copy_linked_position_and_check_status.c`) e nao encontrei a funcao exata
responsavel pela multiplicacao - so a logica de disguise/copiar forma estava
visivel. Tambem nao havia backup recuperavel da versao anterior (sem
historico de git disponivel na sessao, sem arquivos `.bak` remanescentes).

**IMPORTANTE - mecanica reconstruida, nao extraida do original**: implementei
a partir de julgamento de design, sem fonte exata. Se o usuario lembrar os
numeros originais (chance exata, proporcao da divisao de HP), eles devem
substituir os valores abaixo.

Novo metodo `TryManoevaSplit(ActorRecord target, int damage)` em
`TowerGameController.SpeciesActions.cs`:

- So se aplica a Manoevas SELVAGENS (presentes em `_creatures`); uma Manoeva
  domesticada (familiar/aliado) nao se multiplica nesta implementacao.
- Chance reconstruida: 50% (`RollSpawnRange(2) == 0`) por acerto que nao
  seria fatal.
- So ocorre se houver uma celula livre adjacente (mesma logica de busca usada
  em `TryViperGrabEgg`) e se o HP restante apos o dano for > 1.
- Divide o HP restante pela metade: o clone nasce com `half` HP (via
  `SpawnManagedCreature(..., levelOverride: target.Level, allowSpawnSleep: false)`
  seguido de override de `Actor.Hp`/`Health`), e o Manoeva original fica com
  `half` HP tambem.
- Detalhe tecnico importante: como o dano retornado pela funcao de combate
  ainda NAO foi aplicado ao HP do alvo no momento em que `TryManoevaSplit` e
  chamado (a aplicacao real acontece depois, no pipeline de dano
  diferido), o metodo retorna um dano AJUSTADO (`target.Hp - half`) em vez do
  dano original, para que o pipeline de dano diferido deixe o Manoeva
  original com exatamente `half` HP, sem contar o dano duas vezes.
- Chamado nos dois pontos onde `RevertManoevaDisguise(target)` ja era
  chamado em `TowerGameController.ItemEffects.cs` (dano fisico e
  `SpellOrImpactDamage`), logo apos o calculo de `damage`:

```csharp
if (damage > 0) damage = TryManoevaSplit(target, damage);
```

A habilidade de copiar forma (disguise, `TryManoevaDisguise`/
`RevertManoevaDisguise`) foi mantida intacta e sem alteracoes - as duas
habilidades agora coexistem, como pedido.

## Efeitos graficos das magias - auditoria e pergaminhos sem feedback visual (2026-11-18)

O usuario pediu para "implementar os efeitos graficos das magias". Investiguei
antes de escrever qualquer coisa, porque ja existe um sistema bem extenso e
funcional para isso: `TowerGameController.SpellPresentation.cs` (~560 linhas),
com orbe/projetil que viaja do conjurador ao alvo, explosao de impacto,
parede de fogo (Fire Wall), sprites de mistura de espada do Koh e reflexo de
magia (quando o alvo tem reflexao ativa). Esse sistema ja estava conectado em:

- Bola de cristal (`CastCrystalBall`, `ItemEffects.cs`)
- Varinhas/misturas manuais do Koh (`TryManualMixMagic`, `SpellPresentation.cs`)
- Ordens do familiar (`FamiliarOrders.cs`)
- Menu de inventario / uso direto de itens magicos (`InventoryMenu.cs`)
- Magia nativa de monstros em combate, incluindo habilidades ocultas
  (`hiddenSpellId`) (`Movement.cs`)

Perguntei ao usuario o que exatamente faltava, e ele escolheu duas coisas:

### 1. Pergaminhos (Scroll) sem nenhum feedback visual - CORRIGIDO

Encontrei uma lacuna real: `ApplyScroll` (usado quando um pergaminho e
dado/usado em um alvo - pedra sagrada, confusao, revelar armadilhas, remover
maldicao, passar de andar, converter itens em ouro) so tocava o som
`RetailSfx.Spell`, sem NENHUM efeito visual. E o pergaminho ARREMESSADO
(`ResolveThrownItem`, branch `ItemKind.Scroll`) nao tinha nem som nem efeito
visual algum.

Corrigido:

```csharp
private void ApplyScroll(DungeonItemEntry item, ActorRecord actor)
{
    // Efeito visual generico de magia no local de quem usou o pergaminho - antes
    // nao havia nenhum feedback visual aqui (so o som RetailSfx.Spell).
    Vector2Int scrollCell = actor == _playerActor ? _playerCell : actor == _familiarActor ? _familiarCell :
        actor == _blueCollarAlly?.Actor ? _blueCollarAlly.Cell :
        _creatures.Find(creature => creature.Actor == actor).Cell;
    SpawnFx(_fxMagic, CellPosition(scrollCell));
    switch (item.Subtype) { ... }
}
```

E no branch de pergaminho arremessado em `ResolveThrownItem`:

```csharp
else if (target != null && item.Kind == ItemKind.Scroll)
{
    // Pergaminho arremessado nao tinha nenhum feedback visual/sonoro de magia.
    PlayRetailSound(RetailSfx.Spell);
    SpawnFx(_fxMagic, CellPosition(impact));
    if (item.Subtype == 1) CreateSacredTile(impact);
    else if (item.Subtype == 2) Status(target, StatusId.CONFUSION, 10);
}
```

Ambos em `TowerGameController.ItemEffects.cs`.

### 2. Revisao dos efeitos ja existentes - nenhum bug encontrado

Fiz uma leitura cuidadosa de todo `SpellPresentation.cs` e dos pontos onde ele
e chamado (`TickTurnPresentation` em `Movement.cs`), procurando bugs de logica
(nao de fidelidade de cor/paleta ao jogo original, que eu nao tenho como
verificar sem rodar no editor ou achar a fonte exata no decomp):

- Confirmei que `TickSpellPresentation` NAO e chamada duas vezes por frame
  (os dois pontos de chamada em `Movement.cs` sao ramos mutuamente exclusivos
  da mesma funcao `TickTurnPresentation`, chamada uma vez por frame).
- O ciclo de vida do orbe (`SpellCue.Orb`) e criado/destruido corretamente,
  incluindo no caminho de mistura de espada (`PresentSwordMixture`) e ao
  limpar tudo (`ClearSpellPresentation`).
- A logica de reflexo de magia (`ReflectFrom`) interpola corretamente
  conjurador -> ponto de reflexao -> alvo, com o burst de impacto disparando
  no momento certo (t >= 0.5).

Nao encontrei nenhum bug funcional. Se o usuario notar algo especifico
errado ao rodar no editor (cor errada, timing estranho, FX faltando em
alguma magia em particular), me avisar com o caso especifico para eu
corrigir - sem saber o alvo exato, reescrever paletas/timings seria
chute, nao correcao.

## Correcao: magias elementais (principalmente as de "mix") sem grafico de impacto (2026-11-18)

O usuario testou no editor e confirmou que algumas magias - principalmente
as "mix" (familias elementais compartilhadas entre conjuracao nativa de
monstro e a mistura manual do Koh) - nao mostravam efeito grafico. Pedi para
ele investigar antes de mudar algo, mas como ele pediu para eu mesmo
comparar com o original, fiz o seguinte:

1. Tentei achar a funcao exata de renderizacao de efeito de magia no decomp
   (`src/dungeon/actor/spell_resource_ids_g01008.c`, `begin_actor_spell_action.c`).
   Confirmado: no jogo original, o efeito visual de cada magia e codigo de
   overlay carregado do CD por ID (`load_spell_effect_code` -> `Control_CD`),
   nao algo que sobrevive como C legivel no decomp - mesma situacao do Weadog
   (so visivel como jump table binario). Ou seja, nao da pra confirmar cor
   exata por magia direto no decomp; a logica abaixo vem de consistencia
   interna do proprio codigo do remake, nao do original.

2. Simulei em Python o gerador procedural de sprite da "Mix Magic" de espada
   (`BuildSwordMixtureSprites`) pixel a pixel para confirmar que ele realmente
   desenha algo visivel em todos os 8 frames x 3 paletas (~100-116 pixels
   preenchidos de 1024, por frame/paleta) - NAO esta gerando uma textura vazia/
   invisivel. Esse sistema (usado por `TryManualMixMagic` via
   `QueueSwordMixtureCue`/`PresentSwordMixture`) esta ok.

3. Encontrei o bug real lendo `QueueSpellCue` (usada quando QUALQUER magia e
   conjurada nativamente por um monstro - incluindo as mesmas familias
   elementais usadas pelas misturas manuais do Koh, ver `MixtureFor`):

   - Familias 0,1,2,3 (Breath/Sled/Brid/Rise - grupo "Sword" de mistura):
     o campo `impact` so tinha valor para elemento Fogo
     (`<= 3 when element == Element.Fire => "FX_Fire"`); para Agua ou Vento
     caia no `_ => null`, ou seja, **nenhum efeito de impacto era mostrado**.
   - Familias 7 (Summon), 8 (Sword) e 9 (Sword): cor e/ou impacto fixos em
     azul/agua (`FX_Water`) **independente do elemento do conjurador** -
     um monstro de fogo usando uma magia da familia 8 mostrava respingo de
     agua em vez de fogo.
   - Familia 13 (Wave) e 15 (variante elemental de LoGrave, conforme o
     comentario em `DirectSpellPower`: "LoGrave and its elemental variants"
     para as familias 14/15/16): ambas caiam no grupo visual de status
     (roxo/fumaca, junto com cegueira/sono), em vez de serem elementais como
     a familia 14 (que fica no mesmo grupo `Mixture.Wave`). Isso fazia a
     MESMA familia ter visual diferente dependendo de ser conjurada
     nativamente (roxo fixo) ou misturada manualmente pelo Koh (sempre
     elemental via `MixtureArt`).
   - Familia 14: igual ao caso das familias 0-3, o `impact` caia em `null`
     sempre (nao esta no `<=3` nem em nenhum outro case).
   - Familia 16 (unica magia de familia propria, spell 49): cor fixa verde
     mas impacto fixo "FX_Water" - combinacao incoerente entre si.
   - Familia 5 (parede elemental - fogo/agua/vento, `WallProtectionStatus`):
     a variante de vento (spell 18) caia no mesmo `_ => azul/agua` das
     demais, em vez de verde/vento.

   **Corrigido** em `TowerGameController.SpellPresentation.cs`,
   `QueueSpellCue`: as familias elementais (0,1,2,3,6,7,8,9,13,14,15,16) agora
   caem no caso `_` do switch (cor/impacto baseados no elemento REAL do
   conjurador, mesma formula ja usada e comprovada em `MixtureArt`), em vez de
   valores fixos. So continuam fixas as familias genuinamente nao-elementais:
   veneno (4, verde/fumaca), parede (5, agora com fogo/agua/vento corretos
   por spell id), cegueira (10), paralisia (11), sono (12) e o placeholder de
   giro sem magia (17, spell==0).

**Resultado esperado**: qualquer monstro conjurando nativamente uma magia das
familias "mix" (sword/blade/summon/wave) agora sempre mostra um efeito de
impacto, com a cor certa para o elemento de quem conjurou - antes, varias
combinacoes de familia+elemento nao mostravam nada ou mostravam a cor errada.
Como nao tenho como abrir o editor, pedi para o usuario confirmar se isso
resolve o que ele viu, e me apontar qualquer caso especifico que ainda esteja
errado.

## 2026-11-18 - Armadilhas: assets redesenhados, mola do Go Up, pentagramas brilhando e nova armadilha Go Down

Pedido do usuario em 4 partes, usando os PNGs de
`_Redesigned assets/traps` para a versao Reimagined das armadilhas.

### 1) Substituicao dos sprites da versao Reimagined

Os 16 PNGs de `_Redesigned assets/traps` (blind, bomb, chaos, crack, frog,
go_up, go_up2, poison_trap, prison_trap, reversal_trap, rust_trap, seal_trap,
slam_trap, sleep_trap, slow_trap, upheaval, warp_trap) foram copiados para
`Resources/Reimagined/Tower/Traps/`, renomeados para o nome de recurso exato
que `TrapSprite()` (`TowerGameController.Traps.cs`) espera (ex.: `blind.png`
-> `Blind_trap.png`), com `.meta` novo para cada um (GUID proprio, baseado no
template ja usado em `Reimagined/Items/trap.png.meta` - `textureType: 0`,
`filterMode: 1`, `alphaIsTransparency: 1`). Como `AssetMode.Load` ja procura
primeiro em `Reimagined/...` antes de cair para o classico, nenhum codigo
precisou mudar - so a presenca dos arquivos na pasta certa ja faz a troca.

Nao havia asset redesenhado para a armadilha `Bump`: ela continua usando o
sprite classico (fallback automatico do `AssetMode`), ja que o usuario nao
forneceu esse arquivo.

### 2) `go_up2.png` - mola aberta depois de ativada

Confirmei visualmente que `go_up.png` e a plataforma fechada e `go_up2.png` e
a mesma plataforma aberta com uma mola visivel no meio (o "mola balancando"
mencionado pelo usuario). Copiei `go_up2.png` como
`Go_up_trap_sprung.png` e implementei, em `TowerGameController.Traps.cs`:
- `GoUpSprungSprite()`: carrega e cacheia esse sprite (so existe no
  Reimagined; no Classic fica `null` e o comportamento antigo e mantido).
- `AnimateTrapMarkerEffects()` (chamado todo frame a partir de
  `LateUpdate()` em `TowerGameController.Camera.cs`, logo apos
  `OrientVisibleTrapMarkers()`): quando uma armadilha Go Up ja foi ativada
  (`!trap.IsActive`) e o sprite da mola existe, troca o sprite do marcador
  para `Go_up_trap_sprung` e aplica uma pequena oscilacao continua de
  rotacao e escala (seno no tempo, com uma semente por celula para nao
  ficarem todas sincronizadas) para dar a sensacao de balanco.

### 3) Pentagramas de Seal e Frog brilhando

`seal_trap.png`/`frog.png` sao cada um uma unica imagem de pentagrama
brilhante (sem camada separada de "base" e "brilho"), entao o efeito foi
feito como um pulso continuo de alpha sobre o sprite inteiro do marcador -
mesmo padrao ja usado para o selo do segundo elevador da torre
(`AnimateSecondTowerElevator` em `TowerGameController.SecondTowerElevator.cs`).
Isso tambem foi colocado dentro de `AnimateTrapMarkerEffects()`: para
armadilhas `Seal` ou `Frog`, a opacidade oscila entre ~56% e 100% (multiplicado
pela opacidade base que ja indica se a armadilha esta ativa ou nao).

### 4) Nova armadilha: Go Down

Implementada como espelho direto da Go Up, mas descendo um andar em vez de
subir:

- **`TowerItemTrapManager.cs`**: novo valor `GoDown` no enum
  `TowerTrapEffect`, adicionado tambem em `GeneratedTrapEffects` (entra no
  ciclo normal de sorteio por andar). Em `GeneratedTrapEffect(floor, index)`,
  se o resultado sorteado for `GoDown` e o andar for 3 ou
  `TowerFloorRules.BeldoFloor` (40), ela e trocada por `Slam` - ou seja, Go
  Down nunca aparece nos andares 1, 2 (ja cobertos pela regra generica
  `floor <= 2 => Slam`), 3 ou 40, exatamente como pedido.
- **`TowerGameController.Traps.cs`**:
  - `TrapSprite()`: `GoDown => "Go_down_trap"` (segue o mesmo padrao de nome
    da Go Up, que tambem foge do sufixo generico `_trap` duplicado).
  - `TriggerTrapFor`: novo `case TowerTrapEffect.GoDown`, que liga
    `_trapGoDown = true` quando quem pisou foi o jogador e o jogo esta no
    estado `InTower`. Nao precisei de nenhuma restricao extra de andar (tipo
    a `CanAscendFromFloor` usada na Go Up): como a armadilha nunca e gerada
    abaixo do andar 4, o andar de destino (`_floor - 1`) nunca fica abaixo
    de 3, e `JumpToFloor` nao tem limite inferior - o mesmo mecanismo usado
    pelo elevador para subir funciona igual para descer.
  - `TrapDisplayName`: nova entrada `GoDown => "Go down"/"Descida"`.
  - Novos campos `_trapGoDown` e `_goDownTransition` (espelhando
    `_trapGoUp`/`_goUpTransition`).
  - `PlayGoDownTransition()`: corrotina identica em estrutura a
    `PlayGoUpTransition()` (fade para preto em 0.3s, espera 2s, chama
    `CompleteTrapDescent()`).
  - `CompleteTrapDescent()`: `_towerRun.JumpToFloor(_floor - 1)` (com
    `Mathf.Max(1, ...)` como protecao extra), reconstroi o andar e mostra a
    mensagem "Você cai para o Andar X".
- **`TowerGameController.Movement.cs`**: logo apos o bloco que consome
  `_trapGoUp`, novo bloco igual para `_trapGoDown`, chamando
  `PlayGoDownTransition()`.
- **`TowerGameController.cs`**: `_goDownTransition` adicionado ao guard de
  input (ao lado de `_goUpTransition`) e resetado para `false` junto com
  `_trapGoUp` ao trocar de andar/area.

**Assets gerados para a Go Down** (nao existia nenhuma referencia no decomp
nem nos assets redesenhados para essa armadilha nova - ela nao existe no jogo
original, entao os dois sprites abaixo sao criacoes minhas, geradas
proceduralmente com Python/Pillow, e nao arte feita a mao):
- `Resources/Reimagined/Tower/Traps/Go_down_trap.png` (1254x1254, com
  `.meta` seguindo o mesmo template das outras texturas Reimagined): um
  alcapao com aro de metal escuro, duas portas de madeira com tiras de
  ferro em X e uma fresta escura central, no mesmo estilo "botao 3D" das
  demais armadilhas redesenhadas, mas em tons terrosos/metal escuro (em vez
  de dourado/azul da Go Up) para diferenciar visualmente "descer" de
  "subir".
  mesma posicao/escala que as demais (usa o mesmo `TrapMarkerWidth` e
  `CreateTrapMarker` de sempre).
- `Resources/Tower/Traps/Go_down_trap.png` (80x60, `.meta` igual ao
  template classico): um disco simples marrom com centro mais escuro,
  seguindo o mesmo estilo "blob" borrado e de baixa resolucao dos outros
  sprites classicos (que tambem sao discos coloridos simples, nao pixel art
  detalhado).

Como nao tenho acesso ao Editor, nao pude conferir visualmente dentro do
jogo (escala, enquadramento no marcador, contraste no chao da torre) - pedi
para o usuario revisar esses dois sprites e a animacao da mola/pentagramas
in-game e avisar se algo precisar de ajuste.

## 2026-11-18 - Imagens grandes movidas para StreamingAssets (carregamento assincrono)

Pedido do usuario: mover para `Assets/StreamingAssets` os graficos que podem ser
streamados, para facilitar a edicao e melhorar o carregamento na versao Web.

### O que foi movido (Resources -> StreamingAssets/Media)

Destino escolhido: `Assets/StreamingAssets/Media/<mesmo caminho relativo>`, seguindo
a convencao que ja existe no projeto (`Media/Manual`, `Media/Portraits`,
`Media/Prologue`, overlay `Media/Reimagined`). `StreamedMediaUrl()` monta a URL
sempre a partir de `Media/`, entao usar `StreamingAssets/Title` direto exigiria
um segundo caminho de carregamento - preferi nao criar essa excecao.

- `Title/AngelOpeningFrames.png` (sprite sheet 1700x260, 10 quadros do anjo)
- `Title/JordaImpactStar.png`
- `Title/Newborn.png`, `Title/WreathResting.png` (cena do nascimento)
- `Title/RainCast/{Aunt,Grandpa}{Back,Front,Side}.png` (6 poses do flashback da chuva)
- `Tower/Entrance/KewneDialogueSkip.png` (icone de pular dialogo, 2.3 MB)

Ficaram em Resources de proposito (pequenos, ou nao sao imagens que podem
streamar): `Title/RetailEffects/*` (Crystals, Flare0-9, shader TitleLens,
data.json - total poucos KB e o shader nao pode ser streamado),
`Title/AuntRain`, `Title/GrandpaRain` (40x48 px), `Title/Manual/` e
`Title/Wreath*` remanescentes. Os `.meta` antigos desses arquivos foram
removidos e os novos foram gerados com GUID novo.

Os PNGs redesenhados de traps e a Go Down continuam em Resources: sao usados
em gameplay a todo momento e pequenos o bastante para o custo de Resources
nao ser relevante.

### Novo loader: `TowerGameController.StreamedMedia.cs`

- `StreamMediaTexture(relativePath, filterMode, wrapMode)`: cache por caminho
  (`_streamedTextures`), baixa via `UnityWebRequestTexture` (funciona em WebGL,
  onde `Resources` ja e empacotado mas StreamingAssets precisa de request),
  resolve overlay/classic com `AssetMode.ResolveMedia` e respeita o caso
  "redesigned-only" (Classic nao mostra nada). Enquanto nao carrega, retorna
  `null` e dispara a requisicao; quando chega, a proxima chamada devolve a textura.
- `StreamMediaSprite(relativePath, pixelsPerUnit)`: monta `Sprite` com pivot
  0.5/0.5. `pixelsPerUnit` foi conferido em cada `.meta` original antes de mover:
  48 para o elenco da chuva, 96 para Newborn/WreathResting. Errar esse valor
  deixa o sprite na escala errada na cena.
- `ReleaseStreamedTextures()`: libera tudo quando o estilo Classic/Reimagined
  muda (`OnAssetModeChanged`) e no `OnDestroy`. Cache sem LRU de proposito:
  varias dessas imagens ficam visiveis ao mesmo tempo (tia + avo no flashback),
  entao descartar uma no meio da cena a faria sumir.

### Call sites atualizados

- `TowerGameController.Prologue.cs`: `StartPrologue` e `DrawPrologueAngel`
  (Angel usa `Bilinear` + `Repeat`, como o original; o timer do voo so e
  reiniciado quando a textura chega, para nao perder os primeiros quadros);
  `PlaceBirthSprite` (ppu 96); `SetRainPose` (ppu 48); `DrawJordaImpactStars`
  (Point + Clamp, como o original).
- `TowerGameController.Tutorial.cs`: `DrawDialogueSkipPrompt` (Bilinear + Clamp).
- `TowerGameController.AssetMode.cs` (`OnAssetModeChanged`) e
  `TowerGameController.FloorMesh.cs` (`OnDestroy`): chamam `ReleaseStreamedTextures()`.

Balanco de chaves/parenteses conferido em todos os arquivos tocados.

### Pendente

- A "tela de titulo" em si nao esta em Resources como uma imagem unica. O
  que existe grande ali e o `AngelOpeningFrames` (ja movido); o resto da
  tela de titulo e RetailEffects, que ficou em Resources por ser pequeno.
- Bump trap: o usuario pediu para usar uma imagem de rocha como sprite da
  Bump. O arquivo nao estava acessivel no ambiente, entao NAO foi gerado
  `Resources/Reimagined/Tower/Traps/Bump_trap.png`. Quando o arquivo chegar:
  remover o fundo branco (para ficar transparente, como os outros traps), salvar
  com esse nome e criar o `.meta` com o template Reimagined.

Nao foi possivel testar em Unity (sem Editor). Pedi para o usuario verificar,
principalmente na build Web, se as pocas de Title/Prologue/chuva aparecem
com a escala certa.

## 2026-11-18 - Silver: retrato Reimagined e correcao de regressao do movimento para StreamingAssets

### Retrato da Silver (Reimagined)

`SilverPortrait` (`TowerGameController.StoryActors.cs`) agora e uma propriedade:
Reimagined usa `Dialogue/Grandpa_variant1_frame0` (arquivo so-Reimagined, ja
listado como `*` em `Resources/Reimagined/media_overlay.txt`); Classic mantem
`Dialogue/Grandpa_variant0_frame0`, porque o Classic nao tem a variante 1.

### Regressao corrigida: sprites da Silver (RainCast)

`RacetrackResidentSpriteView` (sprites Front/Back/Side do Grandpa, usados pela
Silver) ainda carregava `Title/RainCast/*` com `AssetMode.Load<Sprite>`. Como
esses PNGs foram movidos para `StreamingAssets/Media/Title/RainCast` na
mudanca anterior, o carregamento retornava `null`, e o componente caia de volta
para o visual do prefab `NPC_Dar` (modelo errado). Agora ele baixa os cels com
`UnityWebRequestTexture` via `AssetMode.ResolveMedia`, com `filterMode` Point,
`pixelsPerUnit` 48 e pivot 0.5/0.5 (mesmos valores do `.meta` original). Os
renderers do prefab ficam ocultos ate a carga terminar e sao restaurados se ela
falhar.

### Pendente: modelos de Hush e Dr. Hal

Nao consegui confirmar o modelo original destes dois. Achados:
- Hush usa o prefab `NPC_Hush` com `Town_Hush.png` (20x48, recorte de 20x48).
- Dr. Hal usa o prefab `NPC_Dar` (`Town_Dar.png`, 30x29). O comentario em
  `TowerGameController.StoryActors.cs` diz que `Town_Dar` e "o sprite retail do
  velho", mas o codigo deixa o retrato do Hal como `null`, embora o comentario
  diga que ele recebe o retrato do Grandpa. O comentario e o codigo divergem.
- Silver: a documentacao (`Documentation/Racetrack.md`) confirma que o modelo
  original e o Grandpa (cels Aunt/Grandpa), coerente com a correcao acima.

Para corrigir Hush e Dr. Hal de acordo com o original, falta identificar o
registro de residente de cada um no `TOWN.BIN` (metodo usado para a Vivian em
`Documentation/VivianTownSprites.md`: enderecos de residente menos
`0x8007D760`, slot de pessoa, tabelas de apresentacao) ou ter uma referencia
visual do original.

## 2026-11-18 - Sprite Reimagined da armadilha Bump

Imagem de rocha enviada pelo usuario instalada como
`Resources/Reimagined/Tower/Traps/Bump_trap.png` (1024x1024, fundo ja
transparente; alpha quase opaco 250-254 normalizado para 255 para a rocha nao
ficar levemente translucida). `.meta` copiado do template de `Go_up_trap.png.meta`
com GUID novo. `TrapSprite()` ja resolve `Bump` para `Bump_trap` pelo nome padrao,
entao nenhum codigo mudou; o Classic continua com o sprite original.

## 2026-11-18 - RE dos NPCs da cidade (Dr. Hal, Hush, Silver e menores)

Detalhes completos em `Documentation/RetailTownResidents.md`.

- Cada pessoa do retail e registrada por `register_person` (`jal 0x800C3050`,
  115 chamadas no TOWN.BIN): slot = `F_act_<nome>` - 62. Varios NPCs dividem o
  mesmo corpo e mudam so a paleta pelo `SpriteFrameState.clut` gravado no init.
- Resultado: **Hush** = corpo do Tonka com paleta +576 (o `Town_Hush.png`
  anterior estava errado); **Silver** = corpo do Romi/Dar com paleta +576 (os
  cels Grandpa usados antes eram do avo); **Dr. Hal** = corpo do avo (gigi) com
  paleta +640 (antes usava o prefab NPC_Dar).
- `Tools/extract_retail_town_residents.py` gera 63 bancos animados (atlas +
  json com ticks originais) em `Resources/Town/Residents/Retail/`.
- `RetailResidentBanks.cs` aplica o banco por npcId em `Spawn`,
  `SpawnStoryResident` e nos residentes de interior; remove views antigas
  (OriginalTownSpriteView, RacetrackResidentSpriteView, SilverSpriteView,
  TownCharacterSpriteView, TownHumanoidView, WeedyIdleAnimation).
  `MatchHushVisualToKoh` e `SpawnRetailResident` respeitam o banco.
- Excluidos: as 7 garotas, Beldo, Koh, Kewne. Mapeados so os NPCs com
  identidade comprovada (tabela no documento).
- Nao compilado ainda: o shell do PC e uma VM Linux; a compilacao no Unity
  depende de computer use (pendente de ativacao).

### Continuacao - tabelas de falas e casino

- Nas cenas, a tabela de falas `(u16 falante, u16 indice, u32 script)` usa o
  falante = slot de pessoa. Com isso foram mapeados: academia (gym_woman,
  gym_developer, gym_legs, gym_hunter), mestre da loja de monstros (mamonoya),
  cacadores do bar (hunter1-3, ordem assumida), recepcionista e marido do
  racetrack (kicca/dai, inferido) e Jorda (yoda).
- Os atlas nativos `RouletteAttendant` e `CasinoLoser` estavam com nomes
  trocados (pixels batem com os slots 44 e 43); `Casino.cs` agora aplica cada
  um ao residente certo.
- `RetailTownResidentSpriteView.Configure` agora pode ser chamado de novo
  (descarta quadros/visual anteriores); antes, um banco aplicado no Spawn
  impedia o atlas especifico da cena (casino/academia) de entrar.
- Faltam no Unity: o tio (ozisan) na casa da familia e a mae da Cherrl
  (nerdia). Sem identidade comprovada: isaac, chero, shiela,
  monster_shop_hunter, restaurant_hunter, arcade_attendant.

## 2026-11-18 - Familiar aprende magia de bola (10+ cargas)

Pedido do usuario (regra de design, nao veio do decomp):
- "Dar para o familiar" uma bola com 10 ou mais cargas faz o familiar
  aprender a magia em vez de lança-la. Nivel aprendido = cargas / 10
  (mesma formula de `BallSpellLevel`). A bola e consumida inteira.
- Bola de Acid Rain (subtipo 17, magia 49) nao pode ser dada ao familiar
  (`IsGiveableToFamiliar` a exclui; a opcao nem aparece).
- Maximo de 3 magias: usa os 3 slots nativos do registro do ator
  (offsets 8/11/14: id, nivel guardado, nivel), os mesmos que fusao,
  sementes e level-up ja mantem. Se o familiar so tinha a magia nativa
  implicita, ela e gravada no slot 0 antes, para nao ser perdida.
- Se ja conhece a familia da magia: sobe o nivel se o da bola for maior;
  senao recusa sem consumir. Se ja tem 3 e e magia nova: recusa sem consumir.
- A magia aprendida e convertida para o elemento do familiar (como na fusao).
- Funciona na torre e na cidade (na cidade so bolas de 10+ podem ser dadas).
- Bolas com menos de 10 cargas continuam como antes (o familiar lanca).
- IA de suporte (`TryFamiliarSupportMagic`) agora tenta todas as magias
  conhecidas em ordem; a ordem manual e o Mix continuam usando o slot 0.

Arquivos: novo `TowerGameController.FamiliarSpellLearning.cs`;
`TowerGameController.ItemCommands.cs` (IsGiveableToFamiliar, CanGiveToFamiliar,
desvio em ExecuteItemCommand); `TowerGameController.FamiliarOrders.cs`
(TryFamiliarSupportMagic -> TryFamiliarSupportSpell). Nao compilado.

### Isaac, Shiela e piscina

- Isaac = slot 30 (`F_act_ethrk`): o seletor de falas em TOWN.BIN 0x2ADC20
  testa as flags `Ftt_fkoya_isaku_scene00_*` (5214/5215) so para o falante 30.
- Shiela (cartomante) = slot 79 (sem simbolo F_act): unica falante da cena da
  casa da vidente (tabela 0x62A408; texto 0x62C028). Ambos mapeados em
  `RetailResidentBanks`.
- Piscina (overlay 0x51E000): Barry e os irmaos Kim aparecem juntos (mesmo
  script 0x8001AEF0), alem de varios moradores menores. As versoes de roupa
  de banho precisam do pacote da cena da piscina (nao decodificado). O Unity
  hoje nao coloca nenhum deles na piscina.

## 2026-11-18 - Moradores da piscina e Chero

- Chero (violoncelista viajante) = slot 37 `F_act_serohiki`; mapeado em `RetailResidentBanks`.
- Piscina restaurada: pacote de roupas de banho em TOWN.BIN 0x8B8000; extrator gera
  bancos `pool_*`. Novo `TowerGameController.PoolResidents.cs` cria 13 moradores
  (Barry + Irmaos Kim, 2 banhistas, menina, garoto, avo, mulher, cacador, tia,
  homem, avo) com as falas originais (Shift-JIS do overlay 0x51E000) e traducao.
- O antigo `pool_visitor` (texto reconstruido/inventado) foi removido; o Ghosh da
  piscina usa o sprite de roupa de banho original; a `ApplyPoolPresentation`
  so roda quando o NPC nao tem banco retail.
- Posicoes: celulas livres da piscina (posicoes nativas nao decodificadas).
- Nao compilado.

### Evento da Vivian na piscina: os dois irmaos

- Script 0x8001C9B4 (texto TOWN.BIN 0x536312-0x536687), compartilhado pelos falantes
  0x39 (aniki) e 0x3A (otouto). Implementado em `VivianPoolHecklers`
  (`TowerGameController.PoolResidents.cs`), com sprites `pool_aniki`/`pool_otouto`.
- Aparecem so durante o encontro (VivianPoolDateKey 1 ou 2), perto da Vivian. A cena
  completa toca uma vez (`vivian.poolHecklers`); depois so "Bye!".
- "He's been to level N": o jogo imprime um numero; usamos o andar mais alto atingido.
- A condicao exata de aparicao no original nao foi decodificada; o encontro existente
  (convite no teatro, visitas 1-3) ja estava implementado e nao mudou.

## 2026-11-19 - Concerto do Chero e Infusao Magica

### Chero toca musicas na fonte (`TowerGameController.CheroConcert.cs`)
- Depois que a rota da Nico termina (`StoryStage("nico") == StoryComplete`), o Chero volta a aparecer na fonte (`SpawnOutdoorStoryResidents`, celula `chero` 58,72, banco `serohiki`).
- Ao conversar: "Quer ouvir uma musica?" Sim -> lista rolavel com as 35 faixas de `StreamingAssets/Media/Music` (+ "Deixa pra la"); Nao -> fala de despedida. Roteado em `NicoStory` (`npc.npcId == "chero" && stage == StoryComplete`).
- A faixa escolhida toca por `PlayAreaMusic(cue)`; `MusicFileName` escolhe a versao Classica (`Media/Music/<cue>.ogg`) ou a Reimagined (overlay `Media/Reimagined/Music`), e a troca de modo reinicia a faixa via `RestartAreaMusicForAssetMode`.
- `UpdateCheroConcertMusic` (chamado no inicio de `UpdateOutdoorSelfiMusic`) volta ao tema `Town` quando Koh se afasta mais de 9 unidades do Chero; ao entrar num interior a musica da area substitui a do concerto normalmente.
- As falas do Chero neste pos-evento sao novas (nao existem no original).

### Infusao Magica na Loja de Monstros (`TowerGameController.MagicInfusion.cs`)
- Nova opcao "Magic Infusion / Infusao Magica" no menu de servicos do Master (vender / comprar / infusao / so olhando).
- Paginas novas `MonsterShopPage.InfusionFamiliar` (familiar ativo + todos os da cabana, `_bagFamiliars` nao temporarios) e `InfusionSpell` (magias do familiar via `FamiliarSpellList`).
- Cada compra sobe uma magia em +1 nivel por 500G (`MagicInfusionCost`), so se o nivel da magia for menor que o nivel do familiar; senao mostra "(max.)". Grava nos slots nativos 8/11/14 (`WriteSpellSlot`); uma magia nativa implicita e gravada no slot 0 antes. Salva com `PersistTownProgress`.
- Esc/Voltar: lista de magias -> lista de familiares -> servicos.
- Unity compilou sem erros (so o aviso antigo de Theater.cs).

### Fruta do Weedy (`TowerGameController.HomeResidents.cs`)
- Com a casa nivel 3 (`CurrentHomeRank >= 2`), a primeira conversa com o Weedy em casa depois de cada ida a torre da uma fruta aleatoria (ids 1-10 do tipo Fruit: Pita, Pita grande, Tumna, Leva, Leolam, Laev, Roche, Limit, Oleem, Geropita) e depois segue para a oferta do Livro dos Monstros.
- Chave `home.weedy_fruit_given` (zerada em `EnterTower`, igual a Pita da Wreath). Com o inventario cheio ele avisa e guarda a fruta para a proxima conversa. Falas novas (nao originais). Entrada no Debug de quests.

### Bencao do Jorda e Pergaminho de purificacao (`TowerGameController.PriestBlessing.cs`)
- Em qualquer templo, se Koh carrega equipamento amaldicoado, o Jorda inspeciona, da um "*TOC!*" (som `RetailSfx.Punch`) e remove a maldicao de todos de graca (tambem identifica). Gancho no inicio de `TryConstructionStory` (antes das historias do templo).
- Na 3a visita: "Again? Boy, you need a blessing." / "Mumble, mumble..." / *BONK* / "Done. You should feel more fortunate now." -> `temple.priest_blessing` = true (contador em `temple.decurse_visits`).
- Bencao: moedas pegas valem +10% (minimo +1) em `CreditCoinPickup` via `BlessedCoinValue`; em `TowerItemTrapManager.CreateTowerEquipment` o corte do -1 amaldicoado cai 51/1024 (~5 pontos percentuais: espadas/escudos 184->133, varinhas 128->77). A Dark Sword continua sempre amaldicoada.
- Templo nivel 2: depois das falas de historia, o Jorda abre um menu que vende o De-curse Scroll / Pergaminho de purificacao (tipo 5, id 5) por 1000G (`JordaTempleShop`).

### Correcao: texturas de midia 404 (`TowerGameController.StreamedMedia.cs`)
- `StreamMediaTexture`/`StreamMediaSprite` recebiam o caminho sem extensao ("Title/Newborn", "Title/AngelOpeningFrames", "Title/WreathResting", "Tower/Entrance/KewneDialogueSkip", "Title/RainCast/...", "Title/JordaImpactStar"), mas os arquivos em StreamingAssets/Media sao .png -> HTTP 404. Agora o caminho sem extensao recebe ".png" antes de `AssetMode.ResolveMedia` (o overlay Reimagined tambem lista com extensao).

### Correcao: tamanho dos NPCs com sprite retail (`RetailTownResidentSpriteView.cs`)
- Causa: `SpawnActor` aumenta o sprite do Koh em 1.8x (agora a constante `RetailTownResidentSpriteView.KohVisualScale`), mas os moradores vem de `Spawn` sem esse fator, entao com 48 px/unidade apareciam com 1/1.8 do tamanho do Koh (as celulas retail tem a mesma escala de pixel: Koh 42 px, Barry 42 px, Okami 43 px...).
- Correcao: os quadros sao criados com `TownPixelsPerUnit = 48 / 1.8` (~26.67) em vez de escalar o transform; textura sem reamostragem, pixels quadrados. Vale para todos os bancos (cidade, piscina, minigames via NativeMinigameArt) e para o `_pixelsPerUnit` serializado do NPC_Vivian.prefab (48 -> 26.666666).
- Nico (ppu 30) e Selfi (escala 1.54) usam outros caminhos e nao foram mexidos.

## 2026-11-24 - Estabilidade de quadros (7 ajustes)

- **HUD**: `InventoryFittedStyle` (`InventoryLayout.cs`) guarda o estilo ajustado por (estilo, texto, largura, altura); antes medía com `CalcSize` em loop a cada evento do OnGUI. Cache limitado a 4096 entradas.
- **Fundo da segunda torre** (`RetailFloorMesh.cs`, modo 2, 30 Hz): listas reaproveitadas; UVs/índices só na primeira montagem, depois só vértices e cores.
- **`ActorSpriteDepth`**: sem iterador `yield` nos interiores (`AuthoredFurnitureSurfaces`/`CapturedFurnitureSurfaces` em `TownInteriorScene`); `GetComponentsInChildren` só quando `hierarchyCount` muda ou a cada ~4 quadros. O `MaterialPropertyBlock` continua sendo gravado todo quadro de propósito (outros scripts regravam o bloco do mesmo sprite).
- **Novo `TowerGameController.FramePacing.cs`**:
  - `WarmUpRendering()` (no `Start`, durante o título): desenha uma vez, num RT 4x4, cada material carregado (um por shader+keywords) + shaders criados por código + materiais dos FX, 6 por quadro. Substitui a falta de `ShaderVariantCollection`.
  - `PrewarmTowerPresentation()` (em `EnterTower`): bancos do Koh de golpe/desmaio/chocar ovo (`KohSpriteView.PrewarmTowerFrames`), atlas da mistura de espada, brilho da fusão e 1 instância de cada FX.
  - Pool de FX: `SpawnFx` usa `SpawnPooledFx`; `TickFxPool()` no `LateUpdate` devolve as instâncias. A velocidade da partícula é resetada a partir do prefab.
  - `Time.maximumDeltaTime = 0.1` (antes 0.333): depois de uma travada a animação avança no máximo ~3 ticks do retail; abaixo de 10 fps o jogo desacelera em vez de pular.
- Compilado fora do Editor com o Roslyn do Unity (assembly de runtime sem erros). Não testado em Play.

## 2026-11-24 - Performance da torre (escala de renderização + medição de texto)

- **`URP/UrpRenderScale.cs`** (novo): o visual PS1 (`PsxLowResRender` + `AzurePostProcessFeature`) reduz o quadro a 320x240, mas a cena era desenhada na resolução da janela. Agora, a cada quadro (`RenderPipelineManager.beginContextRendering`), o `renderScale` do asset URP fica em 2x a altura baixa (ou 2x `pixelHeight` do retrô, se maior) dividido pela altura da câmera, com upscale Point. Os valores originais do asset são restaurados ao sair do Play (`Application.quitting`), e o evento é desinscrito para não mexer no asset em modo de edição.
- `PsxLowResRender` não cria mais a RT do Built-in quando há SRP ativo (o `OnRenderImage` não roda no URP).
- **Medição de texto com cache** (`CachedTextHeight`/`CachedTextSize` em `InventoryLayout.cs`): caixa de diálogo/log, descrição do inventário, janela do falante, escolhas de história, aviso de pular e prólogo. Os estilos medidos não são alterados depois de criados (se algum passar a ser, o cache fica velho).
- Miudezas: `GUIContent` reaproveitado no botão de configurações; cache de `MonsterTurnSpriteView`/`KewneSpriteView` em `PresentMonsterExhaustion` (limpo em `ClearGenerated`); `DiscoverMinimapItems` a cada 3 quadros.
- Runtime e URP compilados com o Roslyn do Unity. Não testado em Play.

## 2026-11-24 - Texturas das armadilhas Reimagined
- As 19 armadilhas em `Resources/Reimagined/Tower/Traps/` (PNGs de 1254x1254, Bump 1024) agora importam com `maxTextureSize: 256` em todas as plataformas (só o `.meta`; o PNG original não mudou). 1254 não é múltiplo de 4, então antes iam para a GPU sem compressão (~8 MB cada com mipmaps). Todos os usos (`CreateTrapMarker`, `RefreshTrapMarker`, mola do Go Up, selo do 2º elevador) escalam por `sprite.bounds`, então o tamanho na tela não muda.
- `UI/Hud/gold_coin` já estava em 128.
- 7 cópias em minúsculas sem referência (`blind`, `bomb`, `chaos`, `crack`, `frog`, `go_up`, `go_up2`) foram movidas com os `.meta` para `../Old Files/Traps - copias nao usadas (Resources Reimagined)/`.

## 2026-11-24 - Diretriz: otimizar para hardware moderno + cache de retratos e ícones de chão
- **Diretriz do usuário:** o remake deve usar o hardware atual para ficar mais bonito. Otimizar estabilidade de quadros (soluços, desperdício, cache trocando), não economizar memória. Não reduzir arte mostrada em resolução nativa (retratos, UI); só reduzir o que é realmente invisível (sprites no mundo 3D, que sai a 320x240) e explicar o porquê.
- Cache de retratos (`StreamedMedia.cs`): 24 itens / 128 MB (antes 8 / 32 MB, que segurava ~5 retratos de 1024x1536 e fazia retratos animados de 6 quadros recarregarem durante a fala).
- Ícones de chão Reimagined (`StreamingAssets/Media/Reimagined/GroundItems`): PNGs reduzidos de 1254 para 256 px (Lanczos, alfa pré-multiplicado); cópias 1254 em `../Old Files/GroundItems - originais 1254px (StreamingAssets Reimagined)/`, fontes também em `../_Redesigned assets/item_icons`. `LoadGroundItemIcons` agora baixa os bytes e usa `LoadImage` numa textura com mipmaps, filtro Trilinear (o `UnityWebRequestTexture` não gera mipmaps; antes cintilavam). O tamanho no mundo não muda (ppu = max(w, h)).

## 2026-11-24 - Anti-serrilhado: supersamplagem 4x no visual PS1
- `PsxLowResRender.supersampling` (padrão 4; 2 = comportamento anterior). `UrpRenderScale` renderiza a cena a `targetHeight x supersampling` (limitado à resolução nativa) e `AzurePostProcessFeature` reduz em etapas 2:1 bilineares (caixa) até perto de 320x240, então cada pixel baixo é a média de 4x4 amostras. Reduz a cintilação de texturas Point sem mipmaps (atlas da torre/cidade) e das bordas quando a câmera anda ou o zoom está afastado. Os pixels grandes continuam nítidos (upscale Point).
- Filtro anisotrópico não se aplica: os atlas da torre usam Point sem mipmaps.
- `Town/InteriorProps/Glass.png` limitado a 256 (era 2048x2048 sem compressão; o tamanho no mundo usa `48 * width / 128`). `ArcadeGirl_upscayl_4x...png` (sem referência) movido para `../Old Files/Residents - ArcadeGirl upscayl nao usado/`.

## 2026-11-24 - Resolução interna (menu de gráficos) + supersamplagem 8x8
- `TowerGameController.InternalResolution.cs`: seletor no topo do menu de gráficos, salvo em `PlayerPrefs` `ad_internal_resolution` (padrão 240p, independente de Clássico/Reimagined). 240p = 320x240 (original); 480p = 640x480; Nativa = `PsxLowResRender.nativeResolution` (sem a passada de baixa resolução).
- `PsxLowResRender.supersampling` = 8. `UrpRenderScale` agora deixa o `renderScale` ir até 2 (máximo do URP), com a altura renderizada limitada a 2160 linhas: 240p em 1080p renderiza 1920 linhas (8x8 de verdade); 480p fica em ~4,5x; Nativa renderiza a até 2x da tela (2x2) e o blit final do URP faz a média. Upscaling Point só quando a escala é < 1.
- Com escala > 1, o blit final do URP reduz a imagem com filtro linear, então as bordas dos pixels grandes ficam levemente suaves (menos de 1 pixel de tela).

## 2026-11-24 - 480p padrão, pixels quadrados, escala inteira e retratos suavizados
- Resolução interna padrão agora é **480p** (Clássico e Reimagined). Quem já salvou outra opção mantém a sua.
- `PsxLowResRender.ResolveTarget(screenW, screenH)`: a grade é calculada por câmera a cada quadro. `squarePixels` (ligado nos dois modos pixelados): largura = altura x proporção da tela. `integerScale` (só no 480p): altura = altura da tela / n inteiro mais próximo de 480 (540 em 1080p, 480 em 1440p, 540 em 4K). O 240p continua com exatamente 240 linhas.
- `UrpRenderScale`: no modo de escala inteira o `renderScale` fica em 1 ou 2, para o caminho grade -> intermediário -> tela ser todo em múltiplos inteiros (2x em 1080p = supersamplagem 4x; 1x em 1440p = 3x).
- Retratos (`StreamImage`/`LoadPortrait`): baixados como bytes e decodificados com `LoadImage` numa textura com mipmaps. Imagens >= 512 px (pinturas Reimagined) usam Trilinear; menores (pixel art Clássica ampliada) continuam Point. `TextureBytes` conta os mipmaps no orçamento do cache.

## 2026-11-24 - Texto nítido no HUD (CrispLabel)
- `TowerGameController.CrispText.cs`: `CrispLabel(rect, texto, estilo)` substitui `GUI.Label`. No Repaint, desfaz a escala do `GUI.matrix` (layout virtual 640x480) e desenha o mesmo texto no mesmo retângulo com `fontSize x escala` (arredondado para baixo, para nunca ficar mais largo que o medido no layout), então os glifos são rasterizados no tamanho real da tela em vez de esticados. Estilos escalados ficam em cache por (estilo, tamanho); fonte, cor, alinhamento, quebra e rich text são copiados do estilo original a cada uso.
- Cai no `GUI.Label` normal quando não é seguro: eventos que não são Repaint, matriz rotacionada/não uniforme (minimapa) ou dentro de área de rolagem/grupo (`GUIUtility.GUIToScreenPoint` com offset).
- Usado em `DrawHudText` (diálogo, log, inventário, `DrawInventoryFittedText`, `DrawInventoryButton`) e em todas as chamadas diretas de `GUI.Label` (lojas, debug, título, números de dano, teatro, casa do Koh).
- Ainda esticados: menus em `GUILayout` (configurações, gráficos, galeria; a maioria fica dentro de área de rolagem) e botões com texto próprio (`GUI.Button(rect, "texto")`). Em código novo de HUD, usar `CrispLabel`/`DrawHudText` em vez de `GUI.Label`.
- **Fase 2:** `CrispButton(rect, texto/GUIContent, estilo)` substitui todos os `GUI.Button`. O botão real desenha só o fundo (mesma aparência, mesma entrada, tooltip preservado) e o texto vai por cima com `CrispLabel`. Botões sem texto, com imagem ou em lugar inseguro (rolagem) usam o `GUI.Button` normal.
- **Limite conhecido:** dentro de `GUILayout.BeginArea`/`BeginScrollView`, trocar o `GUI.matrix` também transforma o recorte (o mesmo problema que o truque de zoom de editores contorna), então menus em `GUILayout` (configurações, gráficos, galeria, título, casa do Koh etc.) continuam com texto esticado. Deixá-los nítidos exige desenhar o menu inteiro em coordenadas de tela, e aí as texturas do skin padrão (botões, caixas de seleção, sliders) ficam no tamanho nativo (finas e pequenas).

## 2026-11-24 - Menus no estilo do HUD (HudForm): Configurações, Gráficos e Mapeamento
- `TowerGameController.HudForm.cs`: layout próprio linha a linha, em coordenadas virtuais e sem `GUILayout.BeginArea`/`BeginScrollView` (que recortam no espaço da matriz e impediam o texto nítido). Rolagem sem recorte: só as linhas inteiras dentro da área visível são desenhadas; roda do mouse e barra de rolagem arrastável (`BeginHudForm`/`HudFormRow`/`EndHudForm`).
- Controles no estilo do HUD (fundo azul escuro, linhas douradas): `HudFormButton` (usa `DrawInventoryButton`; `confirmSound: false` para voltar/fechar), `HudFormToggle` (caixa dourada), `HudFormSlider` (trilho dourado com botão arrastável), `HudFormChoice` (rótulo + botões lado a lado), `HudFormLabel`, `HudFormTooltip` (dica por linha sob o mouse, mostrada por `DrawSettingsTooltip`). Respeitam `GUI.enabled` (esmaecem e não recebem clique).
- Configurações (`Settings.cs`): linhas de 31 + 4 px = 35, o passo que `HandleSettingsInput` já usa para rolar por teclado; mapeamento usa `MappingRowHeight` (36,4) pelo mesmo motivo. Gráficos (`Graphics.cs`) e a resolução interna viraram linhas do formulário, com os sliders recuados sob o toggle a que pertencem; as regras de habilitação de cada grupo foram mantidas.
- Ainda em `GUILayout` (texto esticado): galeria, menus do título (novo jogo/carregar), checkpoints, casa do Koh (hut), resultados de boliche/corrida, armadilhas, lista de interiores. Converter para HudForm quando for mexer neles.
- **Correção de corte:** larguras de glifo são arredondadas por tamanho de fonte, então texto ajustado no tamanho virtual podia sair maior no tamanho real e ser cortado. `CrispFittedStyle` mede de novo no tamanho real e reduz a fonte até caber (mínimo 70%), só quando o texto cabia no layout virtual; cache por (estilo, texto, caixa). A descrição da resolução interna agora tem altura calculada pelo texto.

## 2026-11-25 - Faixa escura nos interiores (dither da parede sob supersamplagem)
- `KohWallFade.cginc` deixa paredes entre a câmera e o Koh transparentes com dither 4x4 (80% dos pixels descartados). Com a supersamplagem 4x/8x, cada pixel final passou a ser a média de um bloco 4x4, então a trama virou uma faixa escura e lisa acompanhando o Koh. Agora o dither usa a grade de pixels finais: `UrpRenderScale` publica `_AzureDitherPixelSize` (pixels renderizados por pixel final: 8 no 240p, 4 no 480p em 1080p, a escala no modo Nativo) e o include divide a posição de tela por esse valor. Vale para `TownCaptured`, `KohForegroundWall`, `RetailTowerTile`/`Translucent`.

## 2026-11-25 - Texto mais limpo e menos draws no HUD
- **Negrito/itálico reais**: `Resources/UI/OpenDyslexic-Bold/Italic/BoldItalic.otf` (de `../Old Files/opendyslexic`). `CrispFace` (`CrispText.cs`) troca o negrito sintetizado pela fonte real no caminho nítido e nos números de dano. O layout continua medido com o estilo original; `CrispFittedStyle` reduz a fonte se o negrito real ficar mais largo.
- **Sombra**: `CrispShadowLabel` desenha sombra + texto num passo só (estilo ajustado resolvido uma vez), com deslocamento de `round(escala)` pixels de tela nos dois eixos. Antes eram (1, 2) px virtuais esticados (2 x 4,5 px em 1080p), o que parecia um texto duplicado e borrado. O parâmetro `dialogue` de `DrawHudText` não muda mais nada.
- **Grade de pixels**: `CrispScreenRect` arredonda a posição em espaço de tela final (com a translação da matriz). Os números de dano também usam posição inteira.
- **Eventos**: `CrispLabel`/`DrawHudText` saem logo em eventos que não são Repaint (o OnGUI roda 2-4 vezes por quadro) e com texto vazio.
- **Contorno do menu do título**: 4 cópias diagonais em vez de 8 vizinhas (de 36 para 20 desenhos de texto no menu).
- **Sem grupos de recorte** (que deixavam o texto esticado): nomes de familiar no inventário e na ficha; escolhas de história, faixa de familiares, seleção de alvo de item e lista de saves usam linhas do `HudForm` (`HudFormRow(altura, gap: 0)` + `EndHudForm(rowStep)`): só linhas inteiras dentro da área aparecem, a roda anda uma linha por clique e a barra é a do HUD. Faixa de familiares rola até o selecionado.
- Menu "Menu" do título e menu do checkpoint/elevador agora usam botões do HUD (sem GUILayout).
- `DrawHudBorder` (um `GUI.DrawTexture` com `borderWidth`) substitui contornos de 4 faixas (`DrawFlatHudPanel`, caixa do toggle).
- **Fase 2 (mesmo dia):** sem nenhum GUILayout no HUD. Convertidos: casa do Koh (hut, um formulário só), lista de fusão, entregar a familiar, desarmar/reativar armadilha, boliche (menu/regras), corrida (bilhetes/resultado), galeria (abas e controles em retângulos), lista de interiores (F2). Helper `BeginHudPanelMenu(chave, painel)` / `HudMenuLabel(texto, estilo, wrap)` / `HudMenuButton` / `EndHudPanelMenu` (`HudForm.cs`) substitui o padrão "moldura + GUILayout.BeginArea"; cada menu guarda rolagem/altura pela chave.
- `DrawScrollingParagraph(chave, área, texto, estiloDeLinha, rolagem, caracteresVisíveis)` (`TowerGameController.cs`): parágrafo com rolagem sem scroll view, quebrado uma vez por texto em linhas de `BuildTowerLogLines` (quebra com a largura total e só reduz se precisar de barra). Usado no diálogo longo (com o efeito de digitação por linha) e na descrição do Livro do Weedy.
- **`useGUILayout = false`** no `Start` do `TowerGameController`: o evento Layout do IMGUI não roda mais (o HUD inteiro era processado uma vez a mais por quadro). **Não usar GUILayout em código chamado pelo OnGUI**; usar `HudForm`/`HudMenu*`/retângulos.
- Listas de debug (armadilhas, itens, quests) também viraram linhas do `HudForm`; listas longas pulam as linhas fora da tela com `HudFormSkip`. O único `GUI.BeginScrollView` que sobrou é a página ampliada do manual (só imagem).
- Draws invisíveis: `DrawHudFill` ignora cor com alfa ~0 (esse overload de `DrawTexture` usa a cor passada, não `GUI.color`); `CrispLabel`/`CrispShadowLabel` ignoram texto com `GUI.color.a x GUI.contentColor.a` ~0 (fades, opções do título saindo).
- Livro do Weedy: índice mostra só "NN Nome" (sem o número da evolução entre parênteses); cabeçalho "All"/"Todos" (era "All Genus"/"Todos os gêneros").
- Runtime compilado com o Roslyn do Unity sem erros. Não testado em Play.

## 2026-11-25 - Pós-processamento na grade baixa, bloom HDR, AO novo e sombras dos atores
- **Ordem nova** (`URP/AzurePostProcessFeature.cs`): cena supersamplada -> redução em caixa até a grade de `PsxLowResRender` -> efeitos (bloom, AO, composição, quantização retrô) **na grade baixa** -> ampliação direto no alvo da câmera (sem cópia extra em resolução cheia). Antes os efeitos rodavam na imagem de até 2160 linhas, onde bloom/AO de 4 px viravam meio pixel final. No modo Nativa (sem `PsxLowResRender`) os efeitos rodam na imagem inteira.
- A quantização de cor/dither agora roda na grade baixa (antes o dither era calculado em alta e depois tirado na média).
- FXAA só roda sem supersamplagem (`!lowRes && renderScale <= 1`), via `_AzureEffectFlags.x`.
- **Bloom**: HDR ligado no `AzureDreams_URP.asset` (`m_SupportsHDR: 1`); prefiltro com joelho suave + cadeia de reduções/ampliações em duplo filtro (até 6 níveis, mistura 0,7). A composição tem um "ombro" que mantém tudo abaixo de 0,8 e comprime os realces até 1,0 antes da quantização.
- **AO**: 10 amostras com rotação por ruído, comparando com o plano local de profundidade (piso inclinado da câmera não escurece) + desfoque em 2 passes que respeita a profundidade; textura R8, na grade baixa (metade se passar de 720 linhas). Raio 5 px de uma imagem de 480 linhas, alcance 0,8 unidade.
- Valores por passe vão como globais do command buffer (`_AzureSourceTexelSize`, `_AzurePassParams`, `_AzureEffectFlags`, `_AzureBloomTex`, `_AzureBloomLevel`, `_AzureAOTex`): material compartilhado entre passes não guarda um valor por draw. O caminho Built-in (`BuiltinPostProcess.shader`/`OnRenderImage`) não foi atualizado.
- **Sombras** (`Rendering/ActorGroundShadow.cs` + `Resources/Shaders/ActorGroundShadow.shader`, ligadas em `TowerGameController.GroundShadows.cs`): adicionadas automaticamente pelo `ActorSpriteDepth.Awake` (todo ator/morador/familiar). Objetos irmãos do ator (não filhos, para não entrar na varredura/âncora do `ActorSpriteDepth`), destruídos com ele. Pulam atores sentados e de fachada (janela da Cherrl).
  - Clássico: elipse do `render_active_sprite_parts_and_shadows` (decomp): quad 2:1, some 2 unidades acima do chão (`(dz*32+4096)/4096`). Só na torre (o código retail é da dungeon).
  - Reimagined: sombra de contato suave nos pés + silhueta do quadro atual do sprite deitada no chão (comprimento 0,55, para trás e à direita da câmera). Sprites de paleta indexada (shader com "Indexed") ficam só com a sombra de contato (a transparência está na paleta). Respeita o color key do Koh original.
  - Sem stencil (a primeira versão usava o bit 128 e o disco de contato, desenhado antes, cortava a silhueta num "círculo de luz"): sobreposições multiplicam, o que escurece um pouco mais perto dos pés. O chão vem de `TowerGroundY`/`TownTerrainHeight` para a sombra ficar no piso durante pulos.
- Backups: `~/edits/orig/AzureURPPostProcess.shader.bak`, `AzurePostProcessFeature.cs.bak`, `AzureDreams_URP.asset.bak`. Runtime e URP compilados com o Roslyn do Unity; shaders não compilados fora do Editor. Não testado em Play.
- **Ajuste das sombras (mesmo dia):**
  - **Chão:** terreno sob o ator (`TowerGroundY` na torre; `TownTerrainHeight` na cidade **e nos interiores**, que trocam `_townHeights`), limitado a no máximo 0,25 acima da base do sprite. Sem amostrador, usa a base do sprite. Antes era "raiz − 0,55", que enterrava a sombra dos moradores (raiz no chão via `RetailTownActorPosition(.., 0)`).
  - **NPCs:** `NPCController.Awake` também adiciona `ActorGroundShadow` (cobre moradores criados fora do `Spawn`). Falantes sem sprite (Weedy ausente, vestiário) não mostram nada.
  - **Luz fixa no mundo:** `ActorGroundShadow.LightCast` = (0,78, 0, 0,62): nada depende da câmera, então a sombra não gira com ela. As manchas são círculos no mundo (a inclinação da câmera já desenha a elipse do original na tela); a sombra de contato do Reimagined é levemente alongada e deslocada na direção da luz.
  - Atores sem SpriteRenderer (malha 3D) continuam sem sombra.
  - **Correção 2:** o pé de um SpriteRenderer é o **pivô** do sprite (os bancos do Koh/moradores alinham o pivô ao pé; a caixa do quadro inclui a margem transparente abaixo, que afundava a sombra do Koh parado). Sprites com pivô no centro (pivot.y > 30% da altura) usam a base da caixa. O terreno vale sempre, salvo quando está mais de 0,6 acima do pé (ponte).
  - Atores desenhados com **MeshRenderer** (quads do prefab: Wreath, Weedy, caçadores) agora têm a sombra redonda/de contato (sem silhueta), com o pé na base do quad. Atores **sentados** (bar, restaurante) mostram só a sombra de contato. A silhueta fica no pivô (sem deslocamento pela caixa).
- **Fechamento da lista gráfica (mesmo dia):**
  - Menu de gráficos: SMAA (era só um apelido do FXAA) e MSAA (o passe do URP força sem MSAA) saíram do menu; os campos ficam falsos para presets salvos. FXAA só fica ativo na resolução interna Nativa (rótulo "só na resolução Nativa" nos modos 240p/480p, que já fazem supersamplagem).
  - Composição: dither triangular de ±1/255 antes da saída de 8 bits (`_AzureEffectFlags.w`), contra faixas em degradês escuros com HDR; desligado quando o passe retrô quantiza com o próprio dither Bayer.
  - Aquecimento de shaders (`FramePacing.cs`): incluídos ActorGroundShadow, TowerBrazierParticle, TowerNaturalFoliage e TownNaturalSurface.
  - Névoa: ver a seção seguinte (implementada no pós-processamento).

## 2026-11-25 - Névoa por área, clima de cor por área e fractais ao vivo
- **Névoa no pós-processamento** (`PostProcessingController.Atmosphere.cs`, composição do `AzureURPPostProcess.shader`): nenhum shader do jogo aplica a névoa do Unity (sem `MixFog`/`multi_compile_fog`), então `RenderSettings.fog` nunca aparecia na tela; agora é desligada (`PsxFogSetup.DisableFog()`) e a névoa é feita pela profundidade da câmera. O fundo (backdrop não escreve profundidade) recebe uma quantidade própria (`FogSettings.background`).
  - **Clássico:** a do retail (`init_dungeon_view.c`/`setup.c`): `SetFarColor(0,0,0)` + `SetFogFar(0x1000, 0x200)` lidos como preta, linear de 8 a 64 unidades (0x200..0x1000 / 64). O mapeamento dos valores do GTE é interpretação, não curva medida.
  - **Reimagined** (mais visível): torre vermelho-escura 9-24, densidade 0,8, véu de 0,3 no fractal; cidade névoa quente de sol 12-40, 0,42; interiores âmbar escuro 8-20, 0,5.
- **Clima de cor por área** (parte de "Correção de cor"; vale nos dois estilos, como os demais efeitos): torre exposição 0,84, sombras avermelhadas; cidade exposição 1,08, realces dourados e sombras levemente frias, saturação 1,10; interiores luz de lamparina (sombras/realces âmbar, tremulação de 2%, vinheta +0,25). `TowerGameController.Atmosphere.cs` escolhe a zona (título/prólogo = neutro) e faz transição de ~0,5 s.
- **Fractais da torre (Reimagined)**: o Julia agora é calculado ao vivo no `RetailTowerBackdrop.shader` (`AzureFractalLive` em `FractalBackdropFlow.hlsl`, 72 iterações, contagem suave, paleta cosseno, brilho de órbita). Movimento: o formato se transforma (c orbita o valor do andar), gira 4°/s, o zoom "respira" (~22 s), deriva, e as faixas de cor fluem. `CreateFractalBackdrop` só escolhe cor/formato por andar (mesma semente) e devolve uma textura 1x1: acabou o cálculo de 384x384x64 na CPU a cada andar.
- Runtime compilado; shaders não compilados fora do Editor. Não testado em Play.
- **Ajuste (mesmo dia, "névoa forte, fractais feios"):**
  - Névoa reduzida: Clássico preta 16-64 com teto 0,7 (ajuste visual; o perto/teto não vêm do retail); Reimagined torre 11-30 / 0,35 (véu 0,1 no fractal), cidade 16-55 / 0,16, interiores 9-24 / 0,2.
  - Fractal refeito com protótipo em Python da mesma matemática (renders comparados antes de portar): lista curada de `c` com filamentos (`FractalJuliaSets`; valores com miolo grande saíram), 110 iterações, brilho subindo em direção aos filamentos sobre céu escuro, paleta do andar como a textura antiga (escuro/meio/destaque/interior, `_FractalDeep/Middle/High/Interior`), morfose de `c` bem leve (0,006). Corrigido NaN: a contagem suave ficava negativa perto do limite e `sqrt`/`pow` geravam pixels inválidos que o bloom espalhava.

## 2026-11-25 - Fractais v4 (fundo de tela inteira), tiles da torre sem emenda + relevo, auditoria de GC
- **Fractais (Reimagined):** 18 padrões (`FractalPatterns`: 14 Julia quadráticos + 4 cúbicos, cada um com zoom próprio; `_FractalShape.y` = potência, `_FractalPattern.x` = zoom), escolhidos por renders em Python. Paleta mais viva com acento de matiz vizinho (`_FractalAccent`, só perto dos filamentos; a complementar deixava o céu cinza). **Geometria:** no Reimagined o fundo é um triângulo de tela inteira (`ApplyFractalBackdropGeometry`, vértices já em clip space no shader quando `_FractalFlow.x > 0.5`), cobrindo todo o fundo em volta e abaixo da torre; o cilindro retail fica desligado. No Clássico continua o cilindro com as texturas originais.
- **Emenda entre tiles (causa medida):** muitas faces da geometria retail têm UV com intervalo de 32 texels (213 em `geometry_29`, 269 em `geometry_2b`; o normal é 31). A regra de preenchimento do PS1 nunca desenhava essa última linha/coluna, que pertence ao tile vizinho na VRAM; aqui ela aparecia como um fio de outra textura. `BuildRetailFloorMeshes` mapeia intervalos múltiplos de 8 como exclusivos no máximo. Além disso `DilateRetailFace` cresce cada face 2 mm para fechar frestas finas por onde o fundo aparecia.
- **Quinas suaves e volume** (`Shaders/TowerTileRelief.hlsl`, usado pelo `RetailTowerTile.shader`): TEXCOORD1 = retângulo de texels da face (amostras do relevo presas nele, sem vazar do atlas); TEXCOORD2 = (u, v da face, máscara de bordas de `RetailFaceEdgeMask`). Bordas convexas (topo com queda ao lado pelo `TowerGroundY`, topo de parede) ganham brilho de chanfro; côncavas (chão encostado em célula mais alta, pé de parede) ganham sombra de contato; relevo pela luminância da textura (diferenças de 1 texel, luz de cima-esquerda). Opção "Relevo e bordas suaves nos tiles da torre" nos Gráficos (`TowerGameController.TileRelief.cs`, PlayerPrefs `ad_tile_relief`, padrão ligado, global `_AzureTileRelief`). Malhas sem os canais extras ficam com o visual antigo.
- **Auditoria de GC (medida no Editor, em Play, só na tela de título):** Profiler gravando 600 quadros: **0 amostras `GC.Alloc` no PlayerLoop** (o marcador foi validado com o Editor gravado: ~12 KB/quadro só do Editor). Cidade/torre não foram medidas para não gravar save no PlayerPrefs do usuário (backup em `~/edits/orig/playerprefs_backup_2026-11-25.reg`; após o teste só mudaram os contadores de sessão do Unity). Corrigido: `ActorGroundShadow` lia `shader.name` (aloca string) por ator por quadro; agora em cache.
- Shaders `AzureURPPostProcess`, `ActorGroundShadow`, `RetailTowerBackdrop` e `RetailTowerTile` conferidos no Editor (`ShaderUtil.ShaderHasError` = false); scripts compilam no Editor (`unity recompile`). Visual da torre não conferido em Play.
- **Ajuste (mesmo dia):** fractal aproximado (zoom do padrão × 0,55) e sem escurecer as bordas, para os filamentos preencherem a tela inteira em volta do andar (no zoom base o conjunto ficava no meio de um céu escuro). Quinas: faixa convexa mais larga (0,18, queda ao quadrado) e mais leve (0,2); côncava 0,28/0,3; arestas **verticais** de blocos agora viram convexas quando a célula ao lado do bloco é mais baixa que o topo da parede (cantos externos).
- **Música:** `StreamingAssets/Media/Reimagined/Music/Tower3.ogg` era um MP3 com extensão `.ogg` (erro "FMOD: Unsupported file or audio format" ao carregar a música dos andares 10-14 no Reimagined). Renomeado para `Tower3.mp3` pelo `AssetDatabase.MoveAsset` (mesmo GUID) e `media_overlay.txt` regenerado. Todas as outras músicas conferidas pelo cabeçalho.
- **Fractal "sumindo" em alguns andares (mesmo dia):** com a aproximação de 0,55, vários padrões centrados em (0,0) enchiam a tela com o miolo chapado ou com céu vazio, o que parecia "sem fractal". Cada padrão agora tem um centro de vista (`_FractalPattern.yz`), escolhido por busca offline (Python) que pontua filamentos contra céu vazio e miolo grande; ficaram 16 padrões (2 cúbicos ralos saíram). Também: a malha gerada agora sempre monta o fundo (antes só com material de tiles: andares sem material, como um andar aleatório cujo elevador retail não coube, ou andares da segunda torre nessa malha, ficavam sem fundo nenhum), e `BuildRetailBackdrop` usa `backdrop_03` se faltar o pacote.

## 2026-11-25 - Ver através das paredes entre Koh e a câmera (reescrito)
- `Shaders/KohWallFade.cginc` (`ClipKohWall`, usado por TownCaptured, RetailTowerTile/Translucent e KohForegroundWall): o teste antigo era uma faixa no plano do chão diante do Koh e ignorava toda superfície horizontal (por isso o topo das paredes não clareava), com dither na grade de pixels finais (pixels soltos no meio).
- Novo teste, por fragmento: (1) mais perto da câmera que o meio do corpo do Koh (profundidade de vista − 0,25); (2) na tela, dentro da coluna do Koh: largura ≈ 0,42 × altura do corpo projetada para cada lado, dos pés para cima, sem limite superior (a parede inteira à frente dele clareia, topo incluído); (3) acima dos pés + 0,12 (o chão nunca clareia). Koh (pés de `_KohWallFadeTarget`, corpo de 1,6) e o fragmento são projetados com `UNITY_MATRIX_V/VP`, então vale para qualquer giro/inclinação/zoom. Opacidade 0,25 uniforme, borda suave só nas laterais e logo abaixo dos pés.
- Dither 4x4 agora na grade de pixels **renderizados**: com a supersamplagem cada pixel final faz a média de 4x4 (480p) ou 8x8 (240p) deles, e vira transparência lisa. `_AzureDitherPixelSize` continua publicado, mas não é mais usado aqui. Sem supersamplagem (Nativa em 1x) o padrão fica visível.
- Shaders compilados no Editor; não testado em Play.
- **Revisão (mesmo dia):** o teste de tela (coluna do Koh) foi trocado por um teste geométrico no plano de cada superfície (normal pelas derivadas de tela). Faces verticais clareiam quando o plano **separa** a câmera do Koh (lados opostos) e a parede está de frente para a linha de visão (|normal horizontal · direção| ≥ 0,45): a faixa inteira da parede clareia, até `KOH_WALL_SPAN` = 6 de cada lado da linha de visão. Paredes atrás ou ao lado do Koh, mesmo encostadas, ficam opacas. Topos clareiam quando estão à frente do Koh (até `KOH_WALL_THICKNESS` = 2,5) e acima da linha de visão − 0,6. Chão (até pés + 0,12) nunca. Opacidade 0,25.
- **Fractal sumindo a partir do 2º andar da subida (ex.: andar 21):** `ClearGenerated` destrói o triângulo de tela inteira, mas `Destroy` só vale no fim do quadro e o fundo do andar seguinte é montado no mesmo quadro; a referência velha fazia o código reaproveitar (e ativar) o objeto condenado. Agora `ClearGenerated` zera `_fractalScreen` e `_retailBackdropRenderer`.
- **Revisão 2 (mesmo dia, "pega as paredes dos lados"):** o teste de plano infinito clareava paredes à esquerda/direita que ficavam de frente e um pouco à frente do Koh. Agora `TowerGameController.WallFade.cs` (`UpdateKohWallFade`, no `LateUpdate` no lugar do antigo `SetGlobalVector`) lança 3 raios da câmera até o Koh (pés 0,3 / corpo 0,8 / cabeça 1,4) e manda ao shader os planos (`_KohWallPlanes`) e pontos (`_KohWallPoints`) das faces atingidas (até 4; sem acerto, nada clareia). O shader clareia só o que é coplanar a uma face atingida (a fileira inteira daquela parede, até 6 de cada lado) e o topo atrás dela (até 1,6); topo atingido direto só clareia perto do ponto, na direção da visão. Malhas de cenário com shader de "ver através" sem colisor ganham um `MeshCollider` filho "See-through occluder" na camada Ignore Raycast (2), que os raycasts do jogo (`DefaultRaycastLayers`) ignoram; malhas não legíveis em runtime ficam de fora. Varredura quando `_generated`, área ou interior mudam, e a cada 600 quadros.

## 2026-11-25 - Fractal pré-calculado, luz das fontes, sombra de objetos, água e câmera suave
- **Fractal pré-calculado** (`Resources/Shaders/FractalBake.shader`, `BakeFractal` em `RetailFloorMesh.cs`): a cada quadro o Julia é desenhado (`Graphics.Blit`) numa `RenderTexture` de ~2× a grade final (240p→480 linhas, 480p→~1080; Nativa = metade da tela; altura limitada a 180..1080) e o fundo só amostra `_FractalScreenTex` pela posição de tela. Antes era calculado por pixel supersamplado (até ~6 M pixels × 110 iterações). Liberado em `ReleaseFractalBackdrop`.
- **Luz das fontes** (`Shaders/AzureLightPools.hlsl` + `TowerGameController.LightPools.cs`): os shaders de cenário são unlit e ignoravam as luzes do Unity. As 8 luzes pontuais/holofote ativas mais próximas do Koh (braseiros, refletores do teatro, qualquer luz nova) viram poças de luz (queda quadrática, cor × intensidade (máx. 4) × 0,35; holofote: poça a 60% do alcance na direção do cone). Aplicado em RetailTowerTile, TownCaptured e KohForegroundWall (passes URP). A tremulação dos braseiros vem da própria luz. Varredura quando `_generated`/área/interior mudam e a cada 300 quadros.
- **Sombra de objetos:** `ActorGroundShadow` também em itens no chão (`BindGroundItemIcon`), ovos (`CreateEggView`), potes (`TownPotView.Awake`, inclusive carregados) e monstros de exposição (`TownDisplayMonster.Configure`).
- **Água** (`Shaders/AzureWater.hlsl`, em `TownWater` e na água da torre via `_IsWater` no `RetailTowerTranslucent`): os dois estilos ganham ondulação (distorção da textura original por duas ondas cruzadas) e espuma nas margens (pela diferença de profundidade, quebrada por ruído). O Reimagined ganha refração real (`_CameraOpaqueTexture` com deslocamento crescente com a profundidade, sem puxar o que está na frente da água), tingida pela textura da água conforme a profundidade, e brilhos animados. `PostProcessingController.WaterQuality` (1 Clássico, 2 Reimagined, definido no `LateUpdate`); o `AzurePostProcessFeature` pede profundidade/cor (inputs do passe + `requiresDepthOption`/`requiresColorOption` da câmera) e publica `_AzureWaterDepth`/`_AzureWaterRefraction`. **Renderer:** `m_CopyDepthMode` 1→0 (cópia de profundidade depois dos opacos, para a água transparente ler); cópia opaca já em meia resolução (`m_OpaqueDownsampling: 1`). Backup em `~/edits/orig/AzureDreams_Renderer.asset.bak`.
- **Câmera:** giro e zoom com mola amortecida (`SmoothDampAngle`/`SmoothDamp`, 0,22 s / 0,18 s, tempo sem escala) no lugar do lerp exponencial: acelera e desacelera, e apertos seguidos viram um movimento contínuo.
- Tudo compilado no Editor (0 erros/avisos) e shaders conferidos (`ShaderHasError` = false). Não testado em Play.

## 2026-11-25 - Ajustes (água, fractal, paredes na cidade), escorregador e encontro da Vivian na piscina
- **Ver através das paredes:** desligado na cidade aberta (`UpdateKohWallFade`: `_area == Town && !_interior`); interiores e torre mantêm.
- **Água (Reimagined):** cor quase contínua (tom (0,16, 0,36, 0,46) com 25% da textura de 32 texels, que repetia demais), brilhos raros e fracos (pow 60, ×0,12).
- **Fractal "virando uma linha de cor":** o fundo amostrava a textura pré-calculada com `i.pos.xy / _ScreenParams.xy`, que passa de 1 com a escala de renderização do URP; agora `GetNormalizedScreenSpaceUV(i.pos)`.
- **Escorregador da piscina:** toda interação com `TownObject` põe o estado da cidade em `TownDialogue` (`TownEventController.OnObjectInteracted`) e `MoveInTown` só anda em `TownIdle`; o escorregador não abre caixa de diálogo, então o Koh ficava preso na água (e ao lado do escorregador depois de uma recusa). `ReleasePoolSlideInput` volta a `TownIdle` no fim da descida e, nas recusas, no quadro seguinte.
- **Saída da piscina (original, `TowerGameController.VivianPoolDate.cs`):** portas na tabela 0x521720 do overlay da piscina → script 0x53935C..: de roupa de banho o Wotta barra ("Wookieeee!? You going out to town in that?" / "Use the changing room to get changed."), senão "Come again!" e volta à cidade (`0D 00 06`). Antes era só a mensagem "Preciso me trocar primeiro." e saída muda.
- **Encontro da Vivian (decodificado do bytecode 0x533602–0x533D25; falante 12 = Vivian, `57 xx` troca falante, `19 02 1a [ptr][ptr]` escolha, `15 ptr` chamada, `17 ptr` salto):** uma cena contínua desde a chegada: Wotta "Have lots of fun!" → Vivian "Wait for me at the pool side." (vai se trocar e volta) → "Sorry to keep you waiting!…" → "Can you swim?" (opção 1: "Let me see!" e o Koh mergulha, sub-rotina 0x533EA0; opção 2: "What? What's that?") → "Wow, that's great!…" / "You just keep swimming…" → Koh mergulha (0x8001A640, "(Splash.)") → **logo em seguida** "Are you finished? Shall we go now?" ("nadar mais" → "Okay…" → outro mergulho → pergunta de novo) → "Let's go." … despedida → salto para a rotina de saída: Wotta "Come again!" e **cidade** (antes o remake levava para o bar). O Koh veste a roupa de banho automaticamente antes do mergulho e a tira no fim. A detecção da chegada agora espera a Vivian existir (até 3 s) e a coloca ao lado do Koh. Visita 2 só resta para retomar após recarregar.
- Os irmãos (aniki/otouto) no original são só por conversa (falantes 57/58 → 0x536284); a aproximação automática do remake ficou como estava (praticamente não dispara mais, porque a cena é contínua).
- Compilado no Editor; não testado em Play.
- **Vivian no teatro:** 4 tiles mais para baixo na tela (+Z; a porta do teatro fica em Z 27,5, embaixo na tela), aplicado em `Interiors.cs` depois do posicionamento autoral (`cell` e posição). Se o novo ponto estiver bloqueado, cai na célula livre de sempre.

## 2026-11-25 - Teatro: plateia original, dançarinas da Vivian, spotlight e Fon na porta
- **Overlay do teatro:** script VA → arquivo = VA − 0x80010000 + 0x4AD188. Tabela de falas em TOWN.BIN 0x4A1574 com pares `(u32 falante, u32 script)`: plateia = aniki 57, otouto 58, hunter1 52, romi 33; outra tabela em 0x4A1614 com player 1, Vivian 12 e Fon 15. A plateia tem 3 conjuntos de falas (texto em 0x4BD5D8–0x4BDE6E). O flag que escolhe o conjunto não foi decodificado; a escolha segue o estágio da Vivian (**inferência**): antes de ela dançar no teatro, só comédia (+ Romi "I'm in heaven"); com ela dançando ("She was so much livelier at the night club"); rota completa (fãs: "Vivian! I love you!", "L-O-V-E", e o caçador com a Nico, falante 11).
- `TowerGameController.TheaterStage.cs`: `SpawnTheaterAudience` coloca os espectadores nas arquibancadas (Z 23–26), virados para o palco, com os bancos retail (`theater_aniki/otouto/hunter/romi` em `RetailResidentBanks`). Isso substitui o antigo `theater_audience`, que usava o prefab do caçador da loja de monstros com uma fala avulsa. `TheaterAudienceTalk` contém as falas originais com as trocas de falante.
- **Dança da Vivian:** começa no centro do palco (26,5, 1, 14,5), não mais na plateia. As 4 dançarinas de apoio (slots 70–73, bancos `odori1..4`) ficam duas de cada lado, um passo atrás dela, e repetem os movimentos com 0,18 s de atraso. Um spotlight (luz spot + escurecimento na tela) segue a Vivian. Só no teatro; a dança no bar não mudou.
- **Fon na porta do teatro (TOWN.BIN 0x2D6800, "We will finish the preparation soon"):** antes ele ficava para sempre na célula da frente da porta, então não dava para entrar. Agora fica até o dia seguinte ao agradecimento (`fon.theaterDoorDay`, `FonGuardsTheaterDoor`); depois disso sai e o teatro abre (Fon está lá dentro). Saves que já tinham o agradecimento abrem direto.
- **Duração da dança:** antes acabava em 8 s; agora dura o mesmo que a música (`VivianDanceLength`). Reimagined = a faixa inteira (`DanceAtPub.ogg`, 134,8 s). Clássico = o arquivo, que é um ciclo de loop de 16,7 s, tocado duas vezes (33,4 s); a duração exata no original não foi decodificada. Cancelar continua encerrando a dança.
- **Colisão do teatro:** o `heights.bytes` antigo ignorava as paredes (dava para andar por dentro delas e chegar aos bastidores). Ele foi regerado da malha por `Tools/build_theater_heights.py` (backup em `~/edits/orig/theater_heights.bytes.bak`). A célula (x, z) da malha vira o ponto (x, z) da grade, com erro de até meia célula. São andáveis o piso até 0,6 de altura, o saguão (X10–17) e o corredor de trás das arquibancadas (Z28–29). Ficam bloqueados as paredes, o palco, as arquibancadas, os bastidores (Z ≤ 15) e os corredores laterais que levam a eles (X ≤ 9, X ≥ 35), o que fecha a porta de trás do palco.
- **Plateia:** sentada nas fileiras de assentos da malha (fileira Z25 a y 1,5 e Z24 a y 1,0; assentos em X21, 24–25, 28–29 e 32). Fala-se com ela do corredor de trás (alcance 4,3 para `theater_*`). Foram acrescentadas, a pedido, uma mulher (`narder`) e duas crianças (`miru`, `kiku`), que **não existem no original**. Falar com qualquer um deles: Mulher "É bom vocês ficarem quietos ou não trago mais vocês aqui!" → Criança "Olha, mãe, eu sei fazer a dança da Vivian! Tchuu tchuu tchuu!" → Mulher "Ai, ai...".
- Compilado no Editor; não testado em Play. As posições das dançarinas são aproximadas (as posições OSETDT não foram decodificadas), e os espectadores usam a pose idle sobre os assentos.

## 2026-11-25 - Piscina: borda, água, banhistas e meio-fio
- **Borda cintilando:** as paredes do fundo submerso (`BuildPoolBasin`) ficavam no mesmo plano das paredes do meio-fio original e brigavam no depth buffer. O fundo agora fica 2 cm para dentro (`Inset`). Na água, a rejeição da refração passou a ser gradual em vez de um corte seco, e a espuma usa ruído por hash com transição de 0,25 de profundidade.
- **Pontos repetidos na diagonal:** eram o padrão sin×sin dos brilhos e a textura original de 32 texels rolando. Os brilhos agora são raros (6% das células, acendem e apagam no lugar, sem grade), e a textura entra com 8% (antes 25%) na cor do Reimagined.
- **Banhistas:** a linha d'água fica em 60% da altura visível de cada sprite (topo dos pixels opacos do quadro idle em `RetailTownResidentSpriteView.VisibleBodyHeight`), em vez de uma altura fixa: antes a Nico sumia e outros ficavam altos demais. Todos os moradores da piscina com corpo retail (vovô, banhistas, Barry, Kims…) recebem `PoolSwimmerView`; antes só a lista de garotas/Wotta/Ghosh recebia, e os demais flutuavam sobre a água.
- **Meio-fio verde (malha: paredes até y 1,25, superfície 14):** os pontos da grade do anel X17–18/29–30, Z17–18/30–31 agora têm altura 1,25 (o deck é 1,0 e a água 0,75). O limite de altura andável da piscina subiu para 1,26. O passo foi adicionado em `Tools/build_pool_heights.py`; backup em `~/edits/orig/pool_heights_before_rim.bytes.bak`.
- Compilado e shaders conferidos no Editor; não testado em Play.
- **Vestiário das garotas:** a casinha do vestiário tem duas portas (malha: placas sobre X20 e X22, nichos em Z13). O Koh usa a de X20; a Vivian e a Mia (`PlayPoolOutfitChange`) agora entram pela de X22 (`PoolWomenChangingRoomX`).

## 2026-11-25 - Teatro: porta da plateia e parede da entrada; piscina: espreguiçadeiras e meio corpo
- **Teatro:** a porta do saguão para a plateia (malha, superfície 52: X18–19, Z19,75–21,25) agora é andável e leva à área em frente ao palco (Z20–23). Ficaram bloqueados a faixa de fora (Z ≥ 29, e X ≥ 18 em Z ≥ 28) e os bastidores. A malha não tinha parede à direita do tapete de entrada (X18–20, Z28–30); `AddTheaterEntranceWall` cria uma, com a textura das paredes do saguão (material da superfície 19, o shader de "ver através") e um colisor "See-through occluder", para o Koh aparecer através dela como nas outras paredes. A plateia foi para as fileiras Z24/Z25, alcançáveis da frente (alcance de conversa 3).
- **Piscina:** as espreguiçadeiras (superfície 16, assentos a y 1,5 em X31–36, Z19–20) agora são andáveis a 1,5, e o limite de altura da piscina subiu para 1,51 (também em `build_pool_heights.py`). A linha d’água dos banhistas fica a 35% da altura visível (no máximo 0,55 de profundidade). A altura visível é medida no quadro atual; como os atlas não são legíveis pela CPU, a leitura passa pela GPU uma vez. Antes a medida caía num valor padrão e a Nico ficava só com o topo da cabeça de fora.
- Compilado; não testado em Play.
- **Spotlight do teatro (dança e comédia):** o escurecimento era feito com 4 retângulos em volta do buraco de luz, e as emendas, em coordenadas fracionárias depois da escala do GUI, apareciam como um rasgo vertical ao lado do centro do palco. Agora `DrawSpotlightMask` faz um único desenho de tela inteira da textura do spotlight, com coordenadas de textura que põem o círculo no lugar; a borda escura (wrap Clamp) cobre o resto.
- **Piscina, escorregador cintilando:** a malha original não tem superfícies coplanares sobrepostas (conferido nos planos y 1, z 26 e z 27). Quem brigava eram as paredes do fundo submerso (`BuildPoolBasin`) no recorte da água em volta do escorregador, que coincidem com as paredes do escorregador e da borda (superfícies 11 e 18); o afastamento antigo só valia nas bordas externas. Agora cada parede do fundo recua 3 cm para dentro da água, aresta por aresta (normal apontando para o interior do triângulo da água).
- **Piscina: ver através das paredes desligado** (`UpdateKohWallFade` também sai em `PoolOpenRoom`/`PoolClosedRoom`).
- **Meio-fio em volta do escorregador:** os pontos do deck dentro do quadro da piscina que tinham ficado a 1,0 (o recorte da água em volta do escorregador, X28 em Z23–25/28–29) agora estão a 1,25, como o resto da borda.
- **Escorregador (superfícies 17/18, Z26–27):** a calha baixa mais perto da água (X26–28, y 1,25–1,62) é andável a 1,25. A rampa, o topo e a escada (X29–35) são sólidos fora do evento. A interação continua no pé da escada (34,5, 26,5; raio 1,6), alcançável pela lateral ou por X36. Tudo isso também em `build_pool_heights.py`.

## 2026-11-25 - Cáusticas na piscina e poeira nos interiores (Reimagined)
- `Resources/Shaders/PoolBasin.shader` (URP): quando `_AzureWaterRefraction` = 1 (Reimagined), o fundo e as paredes submersas ganham cáusticas: duas camadas Voronoi (F1) animadas cujas costuras claras andam pelo fundo e enfraquecem com a profundidade. O Clássico não muda.
- `TowerGameController.DustMotes.cs` + `Resources/Shaders/DustMote.shader`: poeira fina flutuando nos interiores da cidade, só no Reimagined (fora da piscina, da torre e da cidade aberta). São 60 partículas aditivas numa caixa de 9×2,6×7 que segue o Koh, com ruído leve e fade in/out. Chamado no `LateUpdate` junto com `UpdateLightPools` e incluído no aquecimento de shaders. Não existe no original.
- Compilado e shaders conferidos no Editor; não testado em Play.
- **Sombras de nuvens (Reimagined, cidade aberta):** `AzureLightPools.hlsl` escurece o cenário com manchas suaves que andam devagar (ruído de valor em 3 oitavas sobre XZ, até −24%), controladas pela global `_AzureCloudShadow`. `UpdateLightPools` a define como 1 só no Reimagined fora dos interiores, com fade de 0,5 s. Vale para os 1.644 materiais `TownCaptured` da cidade e, pelo mesmo include, para RetailTowerTile e KohForegroundWall (onde a global fica em 0). Não existe no original.

## 2026-11-25 - Pacote gráfico Reimagined (luz nos personagens, halos, zoom suave, vento, ondas, feixes, hora do dia, transição, DOF)
Tudo só no Reimagined; o Clássico não muda. Nada disso existe no original. Compilado e shaders conferidos no Editor; não testado em Play.
- **Luz nos personagens:** `ActorSpriteDepth.shader` (o shader de todos os atores) aplica as mesmas poças de luz (`AzureLightPools`, ×0,9) e sombras de nuvens do cenário, por vértice. Liga com a global `_AzureActorLight`, definida em `UpdateLightPools`.
- **Pixel art com zoom alto (`Shaders/AzureSharpSample.hlsl`, global `_AzureSharpPixels`):** "sharp bilinear" feito à mão (4 amostras nos centros dos texels, funciona com texturas Point). Dentro do texel a cor é chapada; só a emenda (~1 pixel de tela) é misturada. Só age quando a textura está ampliada (fwidth < 0,7 texel por pixel); fora disso, amostra normal. Aplicado em sprites de atores (pré-multiplicado, sem franja escura; o caminho com color key do Koh Clássico fica de fora), no `TownCaptured` (cor; o alfa do recorte continua da amostra Point) e no `RetailTowerTile` (amostras presas ao retângulo da face no atlas, sem vazar o tile vizinho). A grade baixa do visual PS1 (240p/480p) continua pixelada, porque é intencional.
- **Halos (`Rendering/GlowHalo.cs`):** brilho aditivo pulsante atrás do objeto, de tamanho fixo no mundo. Recebem halo ovos, itens de missão (tipo 0x0D) e os 5 raros de `RollRareFloorItem` (Bow Gun, Dark Sword, Holy Sword, Trained Wand, Roche), via `HasGroundItemHalo`/`CreateGroundItemView`. Os braseiros da torre recebem um halo laranja que acompanha a tremulação da luz.
- **Vento na vegetação:** `TownNaturalSurface.shader` (folhagem, `_SurfaceKind` 1) balança no vertex shader, mais quanto mais alto, com rajadas.
- **Ondas ao nadar (`TowerGameController.WaterRipples.cs`):** anéis que se abrem na superfície da piscina a cada 0,3 s com o Koh nadando (0,9 s parado). Quads com o `DustMote` em modo anel (`_Ring` 1, fila 3100), reaproveitados de um pool.
- **Feixes de luz nos interiores (`BuildInteriorLightShafts`, em DustMotes.cs):** 3 feixes inclinados descendo da parede do fundo (`DustMote` modo feixe, `_Ring` 2), distribuídos no meio da largura da sala. **Posição genérica:** as janelas de cada prédio não foram mapeadas. Ficam filhos do interior.
- **Hora do dia na cidade (`TownTimeOfDay`, Atmosphere.cs):** cada dia da cidade (volta da torre) começa numa manhã fria e clara, chega à cor normal de sol em ~5 min jogados na cidade e vira fim de tarde dourado entre 10 e 18 min.
- **Transição (`ScreenDissolve.shader` + `ScreenTransition.cs`):** o fade preto (`_fadeToBlack`) vira um dissolve com ruído que fecha das bordas para o centro; na torre a borda brilha em roxo. O Clássico mantém o fade chapado.
- **Profundidade de campo nos diálogos de história:** com `_storySpeaker` ativo, a composição desfoca o que está fora da distância do Koh (`_AzureDialogueDof`: quantidade e foco, com fade de ~0,3 s). Não interfere na opção de DOF do menu, que tem prioridade, e só roda com o pós-processamento ligado.

## 2026-11-25 - Bloom dos itens raros, barraca do Shin, cajado do Koh, cassinos, ladrões
- **Bloom dos itens raros:** `GlowHalo.Attach(..., bright: true)` usa um halo HDR (`DustMote` com `_Boost` 2,2) e um núcleo quente com estrela de 4 pontas (`_Core` 1, `_Boost` 3,5) que cintila a cada ~2 s, com valores acima de 1 para o bloom HDR espalhar. Ovos, itens de missão e os 5 raros.
- **Barraca do Shin (bolinhos de polvo):** o vendedor é o falante 0x22 = slot 34 (`F_act_sinn`, banco `sinn`). Ele agora é um morador de verdade (`SpawnStoryResident("dar","shin",...)`, parado atrás do balcão), e o diálogo segue o original (TOWN.BIN 0x2DC76A–0x2DCA96, `ShinStall`): na primeira visita dá uma porção pela inauguração (flag `F_takoyaki_morau` 4811); depois "Octopus balls are …G, do you want to buy some?". Sem dinheiro, ele dá assim mesmo ("you thief!"); recusando, "Is that right? Well, next time maybe.". O preço é uma variável no script (mantido 100G). "(...can't wait any longer)" ficou para a bolsa cheia (ramo não decodificado). A janela de loja inventada não abre mais. **O modelo da barraca não foi encontrado:** não está entre os modelos de prédios extraídos, e as duas capturas da cidade (min/max) só diferem nos lotes de construção. A barraca continua feita com primitivas.
- **Cajado do Koh na torre:** a imagem de teste (corpo + cajado com a conta do jogo) confirmou que as posições extraídas do disco estão certas. Saiu o ajuste manual (+7, −2 px) da pose de frente, que tirava o cajado da mão. A ordem frente/atrás do corpo agora é a do original: na cadeia de partes do PS1 a última parte é desenhada primeiro, e o cajado fica atrás quando é a última. A flag `behind` por pose foi gravada em `KohWandEquipment.json` (`extract_koh_equipment.py` também gera); antes era chutada pelo ângulo.
- **Cassinos:** `Tools/build_casino_heights.py` regera a colisão das duas salas pela malha (antes era tudo aberto). Ficam bloqueados paredes, máquinas, balcão e as caixas de aposta x6/x3/x2; o andável vai até 0,45 de altura (placa do caça-níqueis 0,25, degrau 0,38). Backups em `~/edits/orig/Interior_*casino*_heights.bytes.bak`. Como as caixas agora são sólidas, aposta-se na caixa mais próxima até 1,5 (`NearestRoulettePad`). Posições a pedido (`PlaceCasinoResidents`): atendente do caça-níqueis no nicho atrás do balcão (18,5, 11,5), com conversa através do balcão (alcance 3); o homem que ficava fora da sala (casino_broke) foi para perto da roleta (16,5, 17); o velho ao lado da caixa vermelha (casino_loser) desceu 3 tiles. O apostador usa o retrato do Bet.
- **Ladrões (Picket):** o roubo já seguia o original (rolagem única ao lado do Koh, ação 0x8009). Agora a fuga só aceita passos que afastam do Koh (`StolenItemEscapeStep`); sem nenhum, o ladrão está encurralado, fica parado e só então ataca quem estiver ao lado.

## 2026-11-25 - Fonte cristalina, efeitos de magia, golpes, monstros e ambiente da torre (Reimagined)
- **Fonte da cidade:** `TownWater` ganhou `_Crystal` (só o material da água da fonte, `Construction.cs`: `project.Id == "fountain"`; a piscina e o lago da casa não mudam). Com refração (Reimagined), a água mostra quase só o fundo refratado, ondula 2,4× mais rápido, o fluxo da textura vai a 2,5×, e há brilhos rápidos e anéis de respingo pela bacia (`AzureWaterStyled` em AzureWater.hlsl).
- **Magias (`TowerGameController.SpellVfx.cs`):** todo orbe de magia tem um rastro de partículas, e todo impacto ganha explosão de partículas, luz pontual de 0,45 s (que entra nas poças de luz, ilumina chão e personagens) e um tremor curto de câmera. O estilo vem do gênero (família) e do elemento: fogo = brasas subindo, água = gotas caindo, vento = redemoinho, veneno = fumaça verde, cegueira/giro = fumaça roxa, paralisia = faíscas rápidas, sono = bolhas lentas; nas paredes elementais (família 5), pela cor. **Mix magic do Koh:** pelo elemento e pela arma (`SpellCue.Mix/MixSword`): com espada, cortes brilhantes esticados num arco; com varinha, espiral de faíscas subindo do alvo. Partículas com `DustMote` `_Boost` 1,9 (HDR, entram no bloom).
- **Golpes:** em todo dano apresentado (`PresentTowerHit`), o alvo pisca em branco (`ActorSpriteDepth.Flash` → `_Flash` no shader, decai em ~0,15 s), saem poucas faíscas (4, ou 7 em golpe forte), e há um tremor leve (mais forte se o golpe tirar ≥ 25% do HP máximo). O tremor soma em `TowerQuakeShake` (`ImpactShake`).
- **Monstros:** respiração parada (esticada vertical de 3% a partir dos pés, fase por monstro) via `_Breath` no `ActorSpriteDepth.shader`, ligada para atores com `MonsterTurnSpriteView`. O recuo ao levar dano já existia (`PresentHit`).
- **Ambiente da torre (`TowerGameController.TowerAmbience.cs`):** névoa baixa arroxeada derivando sobre o chão e poeira fina caindo, em caixas que seguem o Koh. Distorção de calor nas tochas ficou de fora.
- **Cassino:** ver através das paredes desligado nas duas salas. A passagem da sala 2 para a 1 (x 23,5, dentro da parede) voltou a ser alcançável: `build_casino_heights.py` abre as células das passagens.
- **Vendedor de camisetas:** `center_pop` (falante 62, banco `oyaji`, falas originais em TOWN.BIN 0x2CEE5A) agora se chama "Vendedor de camisetas".
- **PENDÊNCIA:** extrair os modelos das barracas de camisetas e de bolinhos (Shin). Não estão nos modelos de prédios extraídos nem na malha capturada da cidade (o chão nessas posições está vazio): devem ser objetos carregados à parte, e é preciso decodificar o carregamento de objetos da cidade no TOWN.BIN. A barraca de bolinhos segue feita com primitivas; a de camisetas não tem barraca.
- Compilado e shaders conferidos no Editor; não testado em Play.
- **Ver através das paredes:** agora só na torre (`UpdateKohWallFade`: desligado sempre que `_area != Area.Tower`, ou seja, na cidade aberta e em todos os interiores).
- **Fonte, ajuste:** a malha da fonte tem duas águas: `page_44_clut_32390` = bacia (plana em y 1,25) e `32448` = coluna do jato (2×2, y 1,25–3,38, centro 63,5, 71,5, em coordenadas de mundo). O jato (`_Crystal` 2) é dobrado em parábola no vertex shader (o raio cresce com a raiz da queda, até +0,85 na base) e a textura corre 4× mais rápido. Na bacia (`_Crystal` 1), a textura original é mapeada em coordenadas radiais e a água corre do centro para a borda, suave e sem a distorção extra. A ondulação diminuiu (1,3× e refração 0,006); os anéis de respingo ficaram mais raros e suaves, e só na bacia. Centro e alturas em `_FountainCenter`.
- **Pistas para a extração das barracas (em andamento):** o catálogo completo da geometria da cidade (`extracted_assets/virtual_monsbaia/type_00`, 933 células de catálogo) tem 35 combinações página+CLUT que **não aparecem** na captura `ad_model_town_max`, ou seja, geometria que a captura não estava mostrando (variantes por flag). Elas se concentram nas linhas de catálogo y = 0 (objetos de 7–14 faces), y = 8 (objetos de 5 faces, caixas abertas), y = 14/15 e y = 17. As barracas devem estar entre elas. Próximo passo: renderizar essas células (catalog.obj, na mesma ordem de faces.json) para identificar a de camisetas e a de bolinhos, achar no grid da cena a célula/flag que as ativa e exportar como no `extract_scene_captures.py`.
- **Fonte, ajuste 2:** o jato (`_Crystal` 2) ficou branco e espumoso (55–80% branco sobre a refração, com estrias descendo); a água da bacia ficou quase transparente (o fundo aparece com tom mínimo).

## 2026-11-25 - Portas da cidade (engenharia reversa em andamento) e estoque da Fur
- **Portas:** no original, as portas dos prédios da cidade são objetos animados (`town/map/door.c`: a folha gira de 0 a 0x400 = 90° ao abrir, `open_door_to_target`, e depois troca de mapa), e não fazem parte da malha capturada. Nesta captura (`AzureDreams_3D_models/ad_model_town_max.3dm`, 2 MB de RAM + 1 MB de VRAM), o código das portas começa em **0x800A0668** (`check_door_status_inverted`; o INDEX.md do decomp lista 0x800A2F08 em outra base, com deslocamento −0x28A0). Endereços nesta base: `handle_door_check_result` 0x800A0708, `emit_door_position_effect` 0x800A07E8, `open_door_to_target` 0x800A0884. A RAM tem 6 objetos com esse tratador (0x801EB5AC, passo 0x124). Campos: +0x94 = (z<<16 | x) em 1/64, +0xCC/+0xD0 = x/z em 16.16, +0xA8 = ponteiro para o registro da porta no overlay (0x8001C480…, passo 0x14), +0xA4 = variante/destino, +0x114–0x120 = ponteiros para os objetos internos (modelo). Só o objeto 5, em (54, 53), está como porta de entrada (`emit`), porque os objetos só são criados perto do jogador. **Próximo passo:** seguir +0x114/+0x118 até a geometria da folha da porta, decodificar a tabela de registros de porta no overlay (posição e ângulo de cada porta de prédio) e exportar.
- **Estoque da Fur:** o catálogo original da loja (texto em TOWN.BIN 0xC8E0–0xD3AC) tem Bed, Canopy, Table, Bonsai, Plant, Carpet 1–3, Tiger Fur, Stuffed D., Wall P. 1–3, Painting, Scroll, Poster, Sculpture, Something, TV, Fridge, W Machine, Range, Light, Good Vest, Jacket, Trousers, Shoes, Aura Bike, Booster, Telephone e Trophy, além dos serviços Expand/Remove. É exatamente o que o remake vende (mais a Music Box, que é presente). **Não existe "anel de diamante" no jogo:** o único anel é o "Ring" de rubi ("When you want to express passion. Ruby is the gem."), item de missão (tipo 0x0D) da lista de presentes (Ring, Hand Bag, Roses, Cream, Duck, Music Box), que não aparece no catálogo da loja.

## 2026-11-25 - Presentes à venda na Fur e retrato do Roost
- **Presentes:** são itens do tipo 12, ids 11–15, na tabela de itens do SLUS (registros de 0x14 bytes a partir de 0x8007226C: flags, ícone, nome, descrição, preço de compra/venda). Creme 100/50, Rosas 400/150, Bolsa 1500/1000, Anel 8000/5000 (rubi), Pato 10/7. O campo de ícone diz que Creme, Bolsa e Anel usam o ícone de caixa de presente (o mesmo do item "Box"); Rosas e Pato têm ícones próprios. A loja da Fur tem um menu genérico de compra (TOWN.BIN 0x40D42B), e o Creme é comprado ali na cena do Ghosh (0x40B2FA / 0x40CCEC). A tabela de mercadorias da casa (TOWN.BIN 0x573E8) não tem presentes. **Implementado:** Creme, Rosas, Bolsa e Anel na lista de compra da Fur (`GeneralStock` "gift_*"; vão para o inventário e não entram em "Comprados"). Só o Creme tem prova direta de venda ali; os outros foram colocados por serem da mesma categoria (**inferência**). O Pato (10G) ficou de fora, por ser provavelmente item de evento. Também cadastrados: `inventory_text.json` (nomes e descrições originais), `GroundItemMap.bytes` (ícones de chão 25/28/32) e `item_resale.bytes` (valores de venda, usados nas reações das garotas). Backups em `~/edits/orig/`.
- **Retrato do Roost (Reimagined):** `StreamingAssets/Media/Reimagined/Portraits/Dialogue/Roost_variant0_frame0.png` (de `_Redesigned assets/Portraits/Accepted`), já no `media_overlay.txt` como só-Reimagined; mapeado em `StoryAsk` para o id `roost`.
- **Caçador do restaurante:** a fala dele (TOWN.BIN 0x569427) é do falante 0x34 = slot 52 (banco `hunter1`), mapeado em `RetailResidentBanks` (`restaurant_hunter`). Antes usava o prefab de outro caçador do bar.
- **Restaurante:** a colisão (`heights.bytes`) deixava andar do lado de fora da construção. Agora ficam bloqueados z ≥ 20 (abaixo da parede da porta; a saída é em 17,5/18,5), z ≤ 8, x ≤ 8 e x ≥ 33 (fora das paredes da malha). O interior não mudou. Backup em `~/edits/orig/restaurant_heights.bytes.bak`.

## 2026-11-26 - Portas do Dr. Hal e do templo 2, córrego, jato da fonte
- **Casa do Dr. Hal:** a porta de fachada em (16, 98) era a única residência sem interior ligado em `Resources/Town/Retail/Doors/placements.json`. Agora leva a `Interior_24_dr_hal_house` (**inferência**: a única porta livre).
- **Templo nível 2:** depois da reforma, o lote construído removia a porta de fachada antiga, e só o hospital e a casa do Koh tinham a porta recolocada na entrada do prédio novo (`RetailTown.cs`). O templo foi incluído: a porta vai para a entrada do templo reformado (74, 41) e leva a `Interior_12_temple_2`. A pedido, a folha dessa porta fica invisível e sempre aberta: só o gatilho de entrada continua lá.
- **Córrego (`TowerGameController.StreamWading.cs`):** o Koh afunda 0,32 (até o joelho) ao andar sobre a água do córrego, e a parte dele abaixo da superfície é recortada (`ActorSpriteDepth.SetWaterClip` → `_WaterClip` no shader). A superfície é lida das malhas da cidade com o shader TownWater (a água cristalina da fonte fica de fora). Pontes e pedras de travessia mantêm o Koh por cima. Só visual: o chão andável não mudou.
- **Jato da fonte:** mais transparente (22–42% de branco, antes 55–80%).
- **Portas das construções:** na RAM capturada da cidade, a tabela de objetos por prédio (0x8001C480, registros de 0x14: u16 flags, u16, u8 tipo 3 = porta, u8 interior de destino, u16, u32 script, u16 tipo de objeto, u16 prédio|0xC000, u16 x, u16 z locais em 1/64) põe o **mesmo objeto de porta** (tipo 0x50) na entrada de cada prédio. A folha da porta é um sprite POLY_FT4 de 32×32 (descritor em 0x800F8C44: página 0x17, CLUT 0x780B), o mesmo tipo de textura de `Resources/Town/Retail/Doors`. Agora todo lote construído com interior (biblioteca, academia, teatro, cassino, fliperama, pista, piscina, boliche…) ganha uma folha de porta (estilo Residence) na entrada (`_constructionDoors`), que abre quando o Koh entra (`EnterConstruction`). Casas, hospital e templo já tinham as suas.
- **Fonte, pular dentro:** as faces de água (bacia 32390 e jato 32448) saíram da colisão. Dentro da bacia o chão é a superfície menos 0,35 (Koh com água até o joelho e as pernas recortadas, `FountainWaterSurface`). A borda (1,5) continua exigindo pulo para entrar e sair.
- **Roost:** do outro lado das pontes do córrego, abaixo do Isaac (75, 93) e do par de moinhos da direita (célula 80, 101; antes 37, 86).
- **Dr. Hal (`TowerGameController.DrHal.cs`):** substitui o `HalStory` inventado (renomeado para `HalStoryLegacy`, sem uso) pela cena original de TOWN.BIN 0x6E5809–0x6E698E (falante 0x17): (1) apresentação; pedir sobre a torre o leva à estante ("There should be something in that book..."), os livros desabam (coroutine `HalShelfCollapse`: ele vai até a estante, estrondo, tremor, livros caindo; as posições exatas da estante não foram decodificadas) e ele diz "can't it wait 'til another time?"; (2) e (3) em dias seguintes, o desejo de biblioteca nas duas versões (Ishtaria / Drácula); (4) "If only this city had a Library..." → [I'll build it for you] liga `F_hal_build` (4800, plano da biblioteca no Tonka); (5) com o plano pendente, "What happened about the Library?" (esperar / desistir, que desliga o plano); (6) com a biblioteca em obra ou pronta, "You really are building a Library!". **Inferência:** a ordem avança um passo por dia novo (as checagens de flag do script que escolhem a fala não foram decodificadas). Chaves: `hal.originalStep`, `hal.originalDay`.
- **Passeio da Cherrl (desmaio):** o Koh carregava a Cherrl até um ponto fixo (32, 39), na frente do cassino, e o interior do hospital só carregava depois. Agora ele a carrega até a porta do próprio hospital (entrada do lote `hospital` + 3,75 de aproximação). Dentro (`CherrlHospitalBedScene`), a Cherrl fica deitada no leito em X12–14/Z12–16 da malha (banco `cheril_bed`) e a mãe (Nadia, banco `nerdia`) em pé ao lado, e roda a cena original (TOWN.BIN 0x661361–0x66157E): "I'm really sorry, {name}. I'm always causing trouble for you." / "But I'm still very happy..." / "Phew... I think I'm getting tired." [Get some sleep / See you later] / "Okay. See you again." e a mãe: "It is not unusual for Cherrl to faint. Do not feel guilty about it.". Depois vem a avaliação do Hush, como antes.
- **Templo 2:** a folha da porta fica invisível e sempre aberta; o gatilho de entrada continua no mesmo lugar.
- **Roost, sprite:** `Tools/generate_roost_sprite.py` gera `Resources/Town/Residents/Retail/roost.png/.json`: pixel art no formato dos bancos de moradores (célula de 64, pés a 15 px), parado em 4 direções (lado espelhado pela view, frente e costas), com as cores do retrato aceito (chapéu de palha com faixa vermelha, camisa xadrez, macacão com suspensórios e fivelas, barba e botas). Substitui as primitivas de `PlaceRoost`. Ele se vira para o Koh ao conversar. Não é personagem do original.
- **Retratos:** o Hush usa `drhush_variant0_frame0.png` (Reimagined, de `_Redesigned assets/Portraits/Accepted`, mapeado em `StoryAsk` para `hush`). O retrato `drhal_variant0_frame0.png` foi retirado (o mapeamento do `hal` saiu e o arquivo foi para `Old Files/Portraits - drhal removido (Reimagined)/`). O Dr. Hal fica com o retrato padrão do NPC.

## 2026-11-26 - Banco de sprites de objetos da cidade (itens da general store, barracas), Roost
- **Achado:** a RAM capturada da cidade (`ad_model_town_max.3dm`) tem o banco de sprites dos objetos da cidade em 0x800F4000–0x800FB300, no mesmo formato dos bancos de moradores: animações (u16 ticks, u16 tipo 2, u32 cadeia de partes) e partes de 12 bytes (flags, GPU 0x2C, x, y, tpage, CLUT, u, v, w, h). Renderizados pela VRAM da captura, saem os móveis e itens da general store e das barracas: luminárias (a Light, animada), escultura de Vênus, pele de tigre, troféu, vasos, TV "bola de cristal"(?), caixa de música(?), uma camiseta com estampa vermelha (a barraca do Koh?) e bolinhos de polvo (1 e 3 em fileira). **Exportados** para `extracted_assets/town_objects/obj_<endereço>.png` (176 sprites + README); a identificação foi feita pela aparência e ainda não está confirmada nos scripts. Alguns objetos usam paletas que não estavam carregadas nessa captura e saem com cor errada.
- **Porquinho do restaurante:** ainda não identificado nesse banco. A tabela de objetos do restaurante (prédio 0x0E) só tem a porta, então a cabeça de porco deve ser outro objeto ou estar em outra captura.
- **Próximo passo para os itens na casa do Koh:** localizar a tabela de objetos dos interiores da casa (como a dos prédios em 0x8001C480) para saber onde cada móvel comprado aparece, e mapear cada item do catálogo (TOWN.BIN 0x573E8) para o sprite.
- **Itens da general store na casa do Koh: gráficos e posições originais (extraídos):**
  - **Mapeamento item → sprite:** `town_map_mod_yorozu_item` (decomp `src/town/map/town_map_mod_yorozu_item.c`, função de campo 180) recebe `object_type` = índice do catálogo + 1 e pega o gráfico em `D_800D21B4[object_type]` (RAM da captura da casa). Têm sprite: Table, Bonsai, Plant, Tiger Fur (4 partes + gráfico), Stuffed D., Sculpture, Something, TV, Fridge, W Machine, Range, Light, Telephone e Trophy. Sem sprite (outro tratamento na função): Bed/Canopy (troca o ator da cama), Carpet 1–3 (grade de piso), Wall P. 1–3 (papel de parede), Painting/Scroll/Poster (objeto de parede com direção, tabela `D_800D2134`), roupas, Aura Bike e Booster.
  - **Posições:** cada módulo de cena da casa (TOWN.BIN, carregados em 0x80010000 a partir dos arquivos 0x3DF000, 0x3EF000, 0x3F3800, 0x3FA000 e 0x651800, todos com a mesma tabela) percorre o vetor de posse (`work+0x3640`) e, para cada item comprado, pega as células na tabela `[categoria 0–9][nível da casa 0–2]` → {quantidade, ponteiro para s16 x, y, ?, direção}. A categoria é o 1º campo do registro do catálogo (0 cama, 1 plantas, 2 mesa/eletrodomésticos, 3 tapetes 1–2, 4 tapete 3, 5 quadros, 6 escultura/TV/luz, 7 cervo, 8 tigre, 9 Something/telefone/troféu; 10–12 não são posicionados). Os itens da mesma categoria ocupam as células na ordem; a função usa (x + 8, y + 8) como célula.
  - **Saída:** `extracted_assets/town_objects/goods_layout.json` (itens com categoria, preço, descrição original, animação, sprite e origem do sprite, mais a tabela de células por categoria e nível) e `goods_NN_<nome>.png` (14 sprites com as paletas da casa).
  - **Conversão aplicada (`TowerGameController.HomeGoods.cs`):** a posição da tabela vira (x + 9,5, y + 9,5) no referencial do `geometry.json` de cada casa e depois passa por `HomeLayoutPoint`, como as outras marcações da casa (a casa 1 é espelhada). O deslocamento foi ajustado contra a malha das três casas: móveis de chão caem em piso e quadros/cervo caem em piso encostado em parede. Acertos: casa 1 17/22, casa 2 44/55, casa 3 58/64 (o resto cai em degraus ou bordas da malha capturada). Os 14 sprites originais ficam em `Resources/Town/Home/Goods` (billboard, 26,67 px/unidade como os moradores) e a tabela em `goods_layout.json`. Cama, tapetes e quadros continuam com os modelos do remake, mas agora nas células originais (quadros girados pela direção da tabela, 90° por passo: **inferência**). Os pontos antigos (`HomeDecorationSlots`) só valem se o JSON faltar. Compilado; não testado em Play.

## 2026-11-26 - Porquinho do restaurante e "comidas" do banco de objetos (investigação, sem resultado)
- **Porquinho:** não está em nenhuma fonte extraída. Ficaram descartados:
  - a tabela de objetos por prédio (0x8001C480): o restaurante (prédio 0x0E) só tem a porta;
  - o banco de sprites da cidade (0x800F4000–0x800FB300), renderizado com as paletas das 45 capturas;
  - os símbolos do TOWN.BIN (só `F_act_tonka`, `FNO_p_came_rotset`);
  - a malha capturada da cidade: a célula (79, 78), em frente ao restaurante, é um pedestal com ícone de 16×16 (página 8, CLUT 29708, UV 128,48), o mesmo de (81, 52)/(88, 52); os pedestais (24, 78)/(24, 80) usam CLUT 29578, UV 128,64.

  Deve ser um objeto criado só com o Koh perto, que nenhuma captura pegou. Para extrair, falta uma captura de RAM/VRAM (save state) com o Koh na frente do restaurante.
- **"Pães/comidas" (0x800F8FA8–0x800F9B34):** com a paleta da casa do Koh, a sequência é a animação de um pote, não comida: o pote fechado, o rosto abrindo a boca, algo brotando, o pote estourando e os cacos caindo, e por fim potinhos coloridos (f9aa4–f9b1c, 6 cores). Os quatro primeiros (f8fa8–f8ff0) mudam só a CLUT do pé. Os pratos do restaurante não estão nesse banco nem nas faixas 0x800E0000–0x80100000 da captura do restaurante (só bancos de personagens).
- **Rosto do pote extraído:** `extracted_assets/town_objects/pot_face/`, com 49 quadros (f9168–f99e4, paleta da casa do Koh) e as folhas `pot_face_sheet.png`/`pot_face_sheet_x4.png`, alinhadas pela origem.
- **Potes decorativos (pedido do usuário; posições inventadas, gráficos originais):** em `TowerGameController.DecorPots.cs`, com os sprites em `Resources/Town/Props/Pots`.
  - **Potinhos coloridos (f9aa4–f9b1c) nas mesas do bar:** saíram das casas genéricas (pareciam copos). Ficam 2 em cada mesa comprida (y 0,75; x 11–14 e 21–24, z 14–16). Os tampos redondos em y 1,12 (15,5/19,5, 18,5) são roseiras e ficam livres. São só decoração.
  - **Vasos grandes da general store (f8bcc, f8c80, f8d10, f8cec):** 4 vasos em x 48,2, z 77,3–80,2. São potes da cidade de verdade: `TownPotView.UseSprite` dá sprite e a mesma caixa sólida dos outros potes, então dá para levantar, soltar e arremessar.
  - **Arremesso na parede:** `TowerGameController.TownPots.cs` chama `PlayPotShards`, que toca a quebra original f95ac–f99e4 (14 quadros, 1/15 s, paleta da casa do Koh) no último ponto livre antes da parede e deixa os cacos (último quadro) no chão, sem colisão.
  - Compilado; não testado em Play.
- **Arremesso de potes na cidade refeito** (`TowerGameController.TownPots.cs`; backup em `~/edits/orig/TowerGameController.TownPots.cs.bak`). A rotina de arremesso do original não está decodificada no decomp (o código de carregar objetos, `carry_event.c`, só tem o movimento do jogador), então as constantes abaixo são ajuste, não valores extraídos.
  - **Voo:** antes era um `Lerp` contínuo por tempo com arco senoidal, que parecia suavizado. Agora anda em passos de 30 Hz, como a lógica do PS1, sem interpolar entre passos: 0,25 de avanço por passo, impulso de 0,06 para cima e gravidade de 0,012 por passo, com teto de 60 passos.
  - **Colisão:** antes o vaso só parava antes de outro objeto. Agora, se no caminho houver parede, prédio, pessoa, ou pote/item mais alto que o fundo do vaso, ele bate e quebra (vasos de sprite deixam os cacos no último ponto livre).
  - **Aterrissagem:** o vaso cai no chão ou em cima de potes e itens (`TownStackTop` = topo de `TownPotTop`/`TownItemTop`).
  - **Colocar no chão:** com outro pote ou item no lugar, o vaso é empilhado em cima dele, em vez de mostrar "Não há espaço para colocar o vaso no chão". A mensagem só aparece se não houver espaço nem em cima. Os itens soltos da cidade já empilhavam (`_townItemStacks`).
  - Compilado; não testado em Play.
- **Arremesso, ajuste:** a mensagem "O vaso bate em algo e se quebra" foi removida. A lógica continua em passos de 30 Hz (mesma velocidade, colisão e quebra), mas a posição desenhada agora é interpolada entre o passo anterior e o atual a cada quadro, então o voo não aparece mais quadro a quadro.

## 2026-11-26 - Esquiva e crítico (original + extras do Reimagined)
- **Fonte:** `resolve_attack_damage_and_effects` (decomp `src/dungeon/effect/screen/change.c`).
  - **Esquiva/erro** (flag 0x04000000 do atacante): popup de valor −1, que vira o texto "MISS!!" (DUNGEON.BIN 0xA3BA8), mensagem no log e nenhum som de golpe.
  - **Crítico** (flag 0x01000000): som 0x700, depois `create_type_212_object(atacante & 0x2000, 4)`, que é um flash aditivo de tela inteira (`draw_fullscreen_fade`: 192/144/96/48 em 4 quadros; vermelho, ou cinza com a flag 0x2000), e então o golpe normal 0x601. O número de dano é o mesmo número vermelho.
  - Os textos originais do log estão no DUNGEON.BIN com codificação de dicionário (0xFB63E…) e não foram decodificados. As frases do log ("X se esquivou do ataque de Y!", "Golpe crítico!") são do remake.
- **Implementação:** `TowerGameController.CombatOutcomes.cs`.
  - `WithItemCombatEffects` anota o erro quando `PrepareDirectionalAttack` devolve null e anota o crítico.
  - `TakeTowerDamageMessages` apresenta as esquivas (popup "MISS!!" branco + log) e, antes do golpe crítico, toca `RetailSfx.Critical` (0x700), dispara o flash de 4 quadros (veu vermelho no IMGUI, já que não há blend aditivo) e escreve "Golpe crítico!".
  - O popup de dano ganhou cor/escala por número (`ShowCombatPopup`).
- **Reimagined:**
  - Crítico: número dourado 1,45× maior, explosão de faíscas douradas, tremor mais forte e flash branco no alvo.
  - Esquiva: imagem fantasma translúcida que desliza para o lado, poeira e o whoosh 0x80E (o original não tem som de esquiva).
- Compilado; não testado em Play.
- **Cor do flash do sprite (Reimagined):** `ActorSpriteDepth.Flash(view, cor)`, com `_FlashColor` no `ActorSpriteDepth.shader`.
  - **Vermelho** (`HitFlash`) quando a unidade é atingida. É o padrão: golpes, críticos e os livros do Dr. Hal.
  - **Verde** (`BenefitFlash`) quando ela é curada ou ajudada (`BenefitFlash(actor)` em `CombatOutcomes.cs`, só na torre):
    - HP subindo (`AdjustItemHealth`, delta > 0);
    - item que aumenta MP, HP/MP máximos, ataque, defesa ou nível (`ApplyInventoryEffect`, que compara antes e depois do novo `ApplyInventoryEffectCore`);
    - status protetor aplicado (Speed positivo, proteções de fogo/água/vento, Damage Guard, Player Side);
    - status nocivo curado.
  - Compilado; shader conferido no Editor (`ShaderHasError` = false).

## 2026-11-26 - Sons de carregar objeto, vídeos do prólogo e colaboração entre agentes
- **Sons de carregar (originais, decomp `src/dungeon/player/object`):**

  | Ação | Função original | Som |
  |---|---|---|
  | Levantar | `try_begin_lift_object` | 0x511 |
  | Levantamento que falha | `update_lift_object` | 0x510 |
  | Arremessar | `begin_throw_carried_object` | 0x512 |
  | Pôr no chão | `update_put_down_carried_object` | 0x50C (0x517 em célula com flag 0x400, não usado ainda) |

  - Extraídos com `Tools/extract_retail_sfx.py 511 50C 517 510`.
  - `RetailSfx.Lift/LiftFail/Throw/PutDown` tocam na torre (`Lift.cs`: levantar, monstro que resiste, soltar, arremessar item) e na cidade (potes em `TownPots.cs`, itens em `TownGroundItems.cs`/`ItemCommands.cs`).
  - Uma primeira versão usava sons escolhidos de ouvido (0x505/0x605/0x508) e foi substituída.
- **Vídeos do prólogo/abertura:** "AudioSampleProvider buffer overflow. 13312 sample frames discarded".
  - **Causa:** o modo `AudioSource` do VideoPlayer, usado no desktop. Nesse modo o áudio passa por um AudioSampleProvider, que transborda quando o decodificador adianta o áudio (durante o preparo ou depois de um quadro perdido). As faixas são AAC 48 kHz, e a de JO001 tem 6,93 s contra 7,73 s de vídeo.
  - **Correção:** `ConfigureCinematicAudio` (`Title.cs`) usa `VideoAudioOutputMode.Direct` em todas as plataformas, como o WebGL já fazia. O volume vai por `SetDirectAudioVolume`, que já existia em `PlayCinematic`.
  - Backup em `~/edits/orig/TowerGameController.Title.cs.bak`. Compilado; não testado em Play.
- **Colaboração Claude + ChatGPT/Codex:**
  - `AGENTS.md`: ponto de entrada curto, com regras e protocolo de passagem de tarefa.
  - `HANDOFF.md`: itens abertos, bloqueados e a testar, e onde cada tarefa parou.
  - `Documentation/CODE_INDEX.md`: gerado por `python Tools/build_code_index.py`; lista cada script com o resumo e os métodos, cada script de Tools e as pastas de Resources.
  - Ao terminar uma tarefa, registrar aqui e atualizar o `HANDOFF.md`. Rodar de novo o gerador do índice ao criar ou renomear scripts.

## Okami e a Capa Azul (bar fechado) — já implementado, documentado em 2026-11-26
- Código em `TowerGameController.OkamiBar.cs` (commit 4f93a64b) e `VivianStory` (`TownStories.cs`), ligado em `Run.cs` (`AdvanceOkamiBarAfterTowerReturn`, chamado antes de o dia avançar), `AmbientTown.cs` (Barten não aparece com o bar fechado) e `StoryActors.cs` (`ShouldSpawnStoryResident`: só a Okami no bar fechado; a Vivian só a partir do estágio 3).
- Fases (`vivian.capeBarPhase`):
  - **Silent:** ao entregar a capa, a fala dela é só "...", sem o "bonitinho".
  - **Closed:** na volta seguinte da torre, o bar fica fechado e só a Okami aparece. "Zzzzz... I'm closing the bar down" leva à bebida (refrigerante) ou à conversa triste. Depois de qualquer uma, ela repete só a última fala ("I've got some work to do...").
  - **Reopened:** na volta seguinte, os moradores voltam, a rota vai para o estágio 3 (a Vivian aparece pela primeira vez no bar), e o agradecimento da Okami ("Thanks to the time I took off...") toca uma vez.
  - Depois disso volta a saudação "Looking cute, as always" (TOWN.BIN 0x6A7DCE).
- Conferido por leitura nesta data; não testado em Play.

## 2026-11-26 — Hooks de contexto, checkpoints e índice oficial (Codex)
- Reforçados AGENTS.md do workspace e do projeto: ler AGENTS/HANDOFF antes de cada tarefa e retomar; buscar CODE_INDEX antes de abrir scripts/consultar Graphify; registrar onde parou e próximo passo.
- Hooks locais em .codex/hooks.json nas duas raízes; Tools/agent_workflow_hook.py injeta notas, exige conclusão/pausa de checkpoint ativo no Stop e preserva o último checkpoint em Interrupt/SessionEnd. Subagentes recebem chave própria. Estado auxiliar ignorado; HANDOFF atualizado com lock/replace sem apagar outras notas. Não infere automaticamente progresso que não foi registrado.
- A confiança de hooks precisa ser revisada pelo usuário em /hooks no Codex CLI, conforme documentação oficial; não foi bypassada nem presumida ativa nesta sessão. Corrigida linha solta `toml` que tornava inválido o .codex/config.toml existente; modelos e demais preferências preservados.
- Tools/build_code_index.py ampliado: todos Assets/Tools C#, Python recursivo, métodos com linhas sem limite de40, pastas de recursos sem limite de profundidade. Descrições ausentes marcadas como inferidas. C# usa detecção lexical de membros, não análise semântica; Python AST.
- Documentation/CODE_INDEX.md regenerado:373 C#,83 Python,226 pastas. Documentation/AgentWorkflow.md documenta instalação, comandos e limites.
- Validação:8 testes Python passaram; TOML/JSON e execução dos callbacks com JSON stdin/stdout verificados; cobertura dos456 caminhos confirmada. Nenhuma lógica do jogo foi alterada nesta tarefa.
- Busca do porquinho do restaurante ainda não identificada: checkpoint paused no HANDOFF contém candidatos6/31 da geometria0 e próximo passo; nenhum candidato foi publicado como extração confirmada.

## 2026-11-26 — Experimento imagegen Koh HD (Codex)
- Criadas duas folhas8x8 de caminhada, baseadas em koh-retail-locomotion.png; ArtExperiments/KohWalkHD contém PNGs, GIFs, prompts e relatórios.
- Tools/check_koh_hd_sheet.py mede limites de alpha, altura/base por direção e gera GIF para conferir a sequência. CODE_INDEX regenerado.
- v1 preferida pela transparência limpa; v2 contém névoa residual. Persistem variações de passada e silhueta; experimento não integrado ao jogo nem aprovado como ciclo pronto. Nenhuma alteração Unity, sem Play Mode.

## 2026-11-26 - Prólogo (travamento, música, sons, Wreath) e despertar em casa
- **Travamento perto do filme da torre:** o console tinha centenas de `IndexOutOfRangeException` por quadro em `MonsterTurnSpriteView.LateUpdate`. O fallback para quadro inválido usava `frame = 0` e ainda estourava com a tabela de quadros vazia; agora só atribui o sprite se `_frames.Length > 0`. O fluxo dos filmes (Rain → JO003 → ReturnInRain, com prazos de preparo/fim) foi conferido e está correto. Ver também a troca para áudio `Direct` nos vídeos (seção anterior).
- **Wreath, tradução:** o inglês já era o original ("... I was prepared..." / "... I was prepared that this / might happen someday."). A tradução, que soava como aceitação, virou "... Eu já esperava..." / "... Eu sabia que isso poderia / acontecer um dia."
- **"Aaaa, ......" / "Guy!" (original, mesma janela, com os movimentos 05 e 09 da Wreath entre as partes):** o texto é revelado devagar (7 caracteres/s). Depois da primeira parte, a Wreath se vira de costas para a câmera, há uma pausa e aparece "Guy!" (`WreathCryVisibleCharacters`).
  - O texto do disco é "Aaaa, ......" / "Guy!" (TOWN.BIN 0x4281CB). O usuário lembrava "Aaahh... Guy...", mas foi mantido o texto do disco.
- **Música:** "Memories of Hero's Father" (sequência town_1511) foi exportada como `Media/Music/MemoriesOfHerosFather.ogg` por `Tools/adsnd/export_extra_cue.py` (mesmo corte de loop e loudness do `export_classic.py`). Toca do nascimento até o fim da conversa do Guy com Nico e Koh pequenos (pedido do usuário).
- **Sons das cenas da chuva** (`TowerGameController.PrologueAudio.cs`):
  - Banco VAB da casa no prólogo, TOWN.BIN 0x3D6000. O opcode de script `1E lo hi` toca 0x07hi:lo.
  - Extraídos com `extract_retail_sfx.py --scene prologue 700..706` para `Sfx/Retail/Prologue70X.wav`.
  - Cena Wreath/tia/avô: 0x705 quando o colar quebra (som ominoso).
  - Volta na chuva: chuva em loop (ruído do 0x704; o loop é do remake, não é um cue do script) desde a primeira fala até a chegada do familiar. Antes de "A... Guy?" tocam 4 batidas 0x702 (esperas de 10/60/10/30 ticks). Na chegada do familiar, porta 0x701 + 0x706 e a chuva para. Depois de "Guy!" tocam 0x703 + 0x704.
  - O papel de cada som foi deduzido pela posição no script e pelo tipo de som. Conferir de ouvido.
- **Despertar em casa** (`WakeUp.cs`): o visitante já está ao pé da cama enquanto o Koh dorme e fala quando ele se levanta (`_wakeUpKohUp`). A entrada pela porta saiu; a saída continua andando até a porta.
- **Weedy** (TOWN.BIN 0x41C47A): cada palavra fica numa linha da mesma janela, como no original ("Get up!" / "Yup!" / "Up!" / "Pp!" / "p!" / "!"), e depois vem "{name}! Yup!". Ela dá 6 pulos com a pose de braços erguidos (banco `action_04`, o movimento 0x1D do script). Vale também para a fala dela na conversa com a Wreath.
- **Nico, despertar do prólogo:** pancada com as duas mãos (banco `action_07`, depois `action_08` para voltar), som 0x606 (`RetailSfx.Punch`) e tremor no impacto.
- Backups em `~/edits/orig/` (`WakeUp`, `Prologue`, `HomeResidents`). Compilado; não testado em Play.

## 2026-11-26 — Koh: correção do objetivo visual (Codex)
- Usuário rejeitou a releitura HD: exige máxima fidelidade ao original, apenas maior qualidade. Esta preferência prevalece sobre a direção anterior.
- Tentativa imagegen direta sobre a folha original salva em ArtExperiments/KohWalkHD/koh-faithful-v3.png, prompt e avaliação em PROMPTS.md. Mais próxima, mas ainda altera cabeça e direções; não aprovada como substituição fiel e não integrada.
- **Despertar da Nico com pancada antes da rota dela** (`TowerGameController.NicoMorningWake.cs`; script em TOWN.BIN 0x41965C–0x4198A8, no módulo de despertar da casa, VA = arquivo + 0x7FC09640):
  - Nico: "Get up!" e "Pow!" (movimento 0x1D dela, 0x17 do Koh); Weedy: "Yup!".
  - Escolha: [Good Morning. Nico.] leva a "It's almost high noon! / Hurry up and get up!"; [Can't you be bit more gentle?] leva a "I can't help my tomboy / attitude, so there!" e depois à mesma fala do meio-dia.
  - Depois: "Here."; Weedy "Get up!"; o script liga a flag 0x93; Wreath: "Thanks again for waking him up / every morning."; Nico: "Don't mention it." / "He will never get up until I / get a good kick into him."
  - **Inferência:** o código que escolhe esse script não foi achado (não há ponteiro direto para ele, e ele não é uma das 7 entradas da tabela 0x3E5000). Ele ocupa a vaga da visita da família em metade das manhãs enquanto `StoryStage("nico") < StoryComplete` (`_nicoPowWake` em `TryStartWakeUpVisit`).
  - A pancada usa `action_07`/`action_08` da Nico, som 0x606, tremor e flash vermelho no Koh. A flag 0x93 não é gravada (sem uso conhecido).
  - Compilado; não testado em Play.

## 2026-11-26 — Koh HD v4: roupa/rosto/mochila (Codex)
- Correções explícitas do usuário: calça marrom; cinza apenas sola do pé; rosto sem distorção; mochila verde fiel.
- Teste menor imagegen4x3 em ArtExperiments/KohWalkHD/koh-details-v4.png, GIF e medidas salvos. Base da silhueta estável0–1px, mas há deriva horizontal e rosto ainda estilizado. Não integrado nem pronto para uso; precisa de alinhamento/refino fiel.

## 2026-11-26 — Kewne retrato HD transparente (Codex)
- Referência do usuário Desktop/frames/Kewne_variant0_frame0.png; imagegen integrada com instruções de fidelidade estrita ao desenho/pose/cores.
- Resultado ArtExperiments/KewnePortraitHD/Kewne_variant0_frame0_hd-v1.png;1254x1254 igual Nico/Aunt redesigned, RGBA com alpha transparente verificado e personagem inteiro sem corte. Prompt e validação na mesma pasta. Mantido separado para revisão; nenhum retrato runtime substituído. Detalhes reconstruídos são interpretação da IA, não extração original.

## 2026-11-26 — Koh sprites v5 com referência de roupa HD (Codex)
- Usada imagem Accepted/Koh_variant0_frame0.png para braceletes, jaqueta vermelha com bolsos, luvas brancas, calça clara enfiada nas botas e detalhes das botas; folha original para cabelo/rosto/proporções; v4 como alvo4x3.
- ArtExperiments/KohWalkHD/koh-details-v5.png e walk-preview-v5.gif,1448x1086; relatório e prompt na mesma pasta. Medidas: base0/0/2px por direção; centro da silhueta18/11/11px, incluindo membros/cabelo. Ainda experimental, sem substituir runtime. Não afirmar fidelidade perfeita nem pivôs validados.

## 2026-11-26 — Koh v5 expandido para folha completa de teste (Codex)
- Usuário aprovouv5 e pediu folha completa SEM sobrescrever original. Imagegen gerou85poses17x5 com idle/8walk/8run por direção.
- ArtExperiments/KohWalkHD/FullSheet-v1: raw PNG2170x725; packed PNG3264x960 células192px, previews caminhada/corrida e atlas-and-validation.json. Espaçamento irregular das linhas corrigido no empacotamento, sem escalar/redesenhar conteúdo, usando recortesY0/165/302/440/577/725.
-85células ocupadas, alpha transparente; original SHA25664984C76D17CEC628D9621AF6195C135D31142C2726714BF19DE347545743692 confirmado intacto. Nenhuma integração ou alteração gameplay. Fases ainda precisam teste visual (walk pouco amplo/repetitivo, ângulos traseiros similares); loader64px não aceita192px sem ajuste separado.

## 2026-11-26 - Presentes para as garotas: conferência contra o original
- **Conferido e igual ao original** (`TownHeroineGifts.Select`, `TowerGameController.HeroineGifts.cs`):
  - Funções reais: `get_group_record_table_entry` e vizinhas em TOWN.BIN, com VA = INDEX do decomp − 0x28A0, por exemplo `find_sentinel` em 0x800A9878.
  - Grupos [11, 7, 9, 10, 8, 12, 13] (0x800D1054) e flags de amor [5230, 5234, 5232, 5236, 5242, 5238, 5240] (0x800D1064), por linha da matriz.
  - Matrizes 4×4 (0x800D1038 → 0x800D0E78…).
  - Filtro: tipo 13 só subtipos 3/4; erva 8 recusada.
  - Fur (grupo 9) com bolinhos: precisa da flag 0x12CB (4811), senão não há resposta. Outros itens do tipo 13 para ela vão para a coluna 3.
  - Linha: flag de amor = 3; 0x11FA (Nico), 0x11FB (Fur) ou !0x4FA (Mia) = 0; contador ≥ 3 ou (Mia e !0x4FB) = 2; senão 1.
  - Coluna: só os tipos [11, 4, 6, 7, 8, 9, 18, 13] (0x800D1074) usam faixas de preço < 100 / < 5000 / resto (0x800D1080); os demais vão para a coluna 3.
  - Contador por grupo com limite 3; aceitar = chamada 0x800A9D00 e incrementar = 0x800A9C18 nas respostas.
- **Corrigido:** o preço de venda usado na coluna ignorava o callback da categoria.
  - O original é `calc_item_value(item, 1)`: value1 × 1, depois o callback 0x8004A4E4 das categorias 4/15/16/17: `v + (v/10)·param`, ×5 com o bit 0x40, mínimo 1.
  - Para presentes só as **bolas** importam (as cargas mudam a faixa); equipamento sempre cai na coluna 3.
  - `GiftSellPrice` agora reproduz isso; antes usava o preço do Barry para equipamento e uma tabela fixa para bolas.
- **Oferta** (SLUS 0x8006C894): é uma janela do próprio Koh (falante 01), só com "[This is for you.]" / "[Well... Nothing.]". O retrato da garota foi tirado dessa janela (a fala dos bolinhos da Fur mantém o dela). O nome na janela continua o da garota (limite do `StoryAsk`).
- Backup em `~/edits/orig/TowerGameController.HeroineGifts.cs.bak`. Compilado; não testado em Play.

## 2026-11-26 — Koh HD ativo somente no redesigned (Codex)
- Nova folha em Assets/AzureDreams/Resources/Reimagined/Tower/KohLocomotion.png +JSON de layout:85poses17x5, célula192, PPU120 (altura próxima do original) e pivôsX medidos na região do cabelo para reduzir deriva. Importador configurado pelo Editor com alpha, Bilinear/Clamp, sem mipmaps/ReadWrite/NPOTscale, RGBA32 e máximo4096 em WebGL/Standalone.
- KohSpriteView usa AssetMode para carregar a folha e selecionar HD apenas em Reimagined, inclusive troca de estilo durante a sessão. Classic conserva a referência original serializada. Assinatura Changed balanceada; cache de sprites por ator liberado na destruição, textura compartilhada não destruída.
- Ataques e ações especiais sem novos frames preservados; equipamento usa pivô do frame retail equivalente ao HD para não deslocar arma/escudo com coordenadas192px. Outros edits preexistentes/concorrentes em KohSpriteView (WadeDepth, wand behind etc.) preservados.
- Editor conectado: compilação sem erros; validação isolada544combinações de pose/direção Classic->Reimagined->Classic->Reimagined, textura/célula/PPU/espelhamento, ataque/lift, equipamento sem deslocamento excessivo e reuso do cache passaram. Sem Play nem PlayerPrefs gravado. Console sem erros atuais; aviso UAC0005 em PipelineDisconnectedResponseTests fora do escopo.
- Scripts reproduzíveis em Validation/KohHD; detalhes Documentation/KohRedesignedLocomotion.md. CODE_INDEX regenerado. Original SHA25664984C76D17CEC628D9621AF6195C135D31142C2726714BF19DE347545743692 intacto. Folha gerada ainda experimental; transições para ações especiais exibem sprites existentes.
- Graphify atualizado com --update --code-only e exclusões das pastas geradas:42fontes reextraídas,28.909nós/85.578arestas. Extração semântica completa exigia chave externa e não foi executada;6JSONs de dados tiveram AST incompleto e mantiveram registros anteriores. Isso não afetou a compilação/validação Unity.

## 2026-11-26 — Koh HD: cadência e ordem da passada (Codex)
- Relato do usuário: rápido demais/pernas trançando. Contatos de diagnóstico mostraram poses geradas repetitivas e ordem irregular de apoio; não há avanço duplo do clock (guard Time.frameCount existente).
- KohLocomotion.json agora define walkFrames/runFrames por direção com quatro poses mantidas por dois intervalos. KohSpriteView aplica curadoria e8/10intervalos/s só na locomoçãoHD (antes10/15). Classic e cadência de poses especiais preservados; velocidade de deslocamento/turnos não alterada.
- Compilação sem erros; ValidateGait.cs mediu10/8/15/10, verificou160seleções de sequência e544poses/direções +ações/equipamento/cache. Sem Play/PlayerPrefs. Prévias walk/run-curated.gif e contatos em Validation/KohHD. A qualidade anatômica da folha gerada continua uma limitação; não afirmar ciclo perfeito nem teste numa partida.

## 2026-11-26 — Koh teste adolescente v6 (Codex)
- Pedido: um pouco mais magro,15anos, topete maior e roupas mais largas. Imagegen editou v5 mantendo identidade/roupa/grade4x3.
- Salvo ArtExperiments/KohWalkHD/koh-teen-v6.png,1448x1086 RGBA12poses, com GIF walk-preview-v6.gif e consistency-v6.json; prompt em PROMPTS.md. Topete mais alto, estrutura mais fina e roupa folgada. Verificados alpha e12células. Somente teste visual, nenhum asset/código runtime substituído; não certificar anatomia/gait pela contagem.

## 2026-11-26 - Blume do Roost, Reversal e sons das armadilhas
- **Blume no campo do Roost** (`TowerGameController.RoostBlume.cs`, chamado depois de `SpawnRoost` em `Town.cs`; pedido do usuário, não é cena original):
  - Depois de entregar o Blume, a partir do primeiro dia novo (`town.roost.firstRewardDay`), um Blume anda bem devagar (0,35/s) na fileira z = 108,5, x 76,5–83,5, do campo de ervas elevado abaixo do Roost (alturas 0,5 em z 107–111).
  - A cada ~2 casas ele para, faz a pose de lançar habilidade (`MonsterTurnSpriteView.BeginAction(casting)`, a mesma da magia nativa de pólen) e solta uma nuvem de pólen.
  - Depois de duas paradas, vira e repete no sentido oposto.
- **Reversal:**
  - Antes a câmera rolava 180° e só o sprite do Koh somava os 180°. Os outros billboards copiavam a rotação da câmera, que cancela o giro, e continuavam de pé na tela.
  - Agora `CameraFacingSprite.ScreenRoll` (180 enquanto a Reversal está ativa na torre, definido em `Camera.cs`) é aplicado por `CameraFacingSprite.Billboard()` em todos os billboards: `CameraFacingSprite` (monstros, itens no chão, moradores), `KewneSpriteView`, `MonsterExhaustedView`, `RetailBrazierFlame` e o próprio Koh (`KohSpriteView` não soma mais o próprio flag).
  - Os marcadores de armadilha ficam fixos no mundo e já viravam com a câmera.
- **Sons das armadilhas** (decomp `src/dungeon/effect/trap.c`):
  - Toda armadilha toca primeiro o som genérico 0x614 (`create_owned_tile_center_effect`) e depois o seu:

    | Armadilha | Som | Função do original |
    |---|---|---|
    | Caos | 0x611 | — |
    | Impacto | 0x612 | — |
    | Sapo | 0x613 | — |
    | Lentidão, cegueira, veneno | 0x615 | `attempt_random_status_effect` |
    | Sono | 0x520 | o mesmo do item de sono |
    | Prisão, selo | 0x50D | `create_four_owner_sprite_effects` / `spawn_source_sprite_effect` |
    | Ferrugem | 0x70A | `apply_chance_based_trap_effect` |
    | Fenda, elevação | 0x818 | — |
    | Teleporte | 0x705 | — |

  - A ligação de prisão, selo, ferrugem, cegueira e veneno é dedução pelos nomes e comentários das funções.
  - O Go Down (não existe no original) toca 0x818 junto do 0x614, para soar diferente do Go Up, que só tem o 0x614.
  - Sons extraídos: `extract_retail_sfx.py 520 50D 70A`.
  - Backup em `~/edits/orig/TowerGameController.Traps.cs.bak`.
- Compilado; não testado em Play.
- **Corrida da pista (conferência):** já implementada em `TowerGameController.Racetrack.cs`, com a corrida pilotada (Koh = jóquei nº 1) e a assistida. A aposta é no vencedor: até 10 bilhetes de 100 G num dos 4 Nyuel, com odds ×3–×9 sorteadas ao entrar no saguão. O prêmio é bilhetes × 100 × odd, pago uma vez nos dois modos (`FinishNyuelRace`/`RaceTicketWon`). O bilheteiro original aposta em **combinação**, então a aposta no vencedor é escolha do usuário. `Documentation/Racetrack.md` foi atualizado.

## 2026-11-26 — Koh teste v7: cabelo volumoso/calça justa/colete curto (Codex)
- Editada v6 com imagegen conforme correção do usuário: volume de cabelo arredondado sem espigões, calça mais ajustada e colete terminando na cintura, mantendo corpo adolescente e acessórios.
- ArtExperiments/KohWalkHD/koh-teen-v7.png,1448x1086 RGBA12poses; GIF/validação e prompt na mesma pasta. Fundo residual da primeira geração removido em segunda chamada imagegen; alpha0 e12células verificados. Sem substituição de assets runtime.

## 2026-11-26 — Koh teste v8: reconstrução do cabelo original (Codex)
- Colete v7 preservado; só leve volume da barra enfiada sobre a bota. Imagegen criou base realmente careca em koh-bald-base-v8.png e depois adicionou cabelo do zero usando cinco vistas idle originais ampliadas sem redesenho e portrait_koh.png como referências.
- ArtExperiments/KohWalkHD/koh-teen-v8.png1448x1086 RGBA12poses, GIF/validação/prompt na mesma pasta. Alpha0 e12células conferidos, cabelo compacto com franja assimétrica/tufo pequeno. Não afirmar réplica exata do original; usuário ainda avalia. Nenhum asset runtime alterado.
- **Corrida não iniciava (corrigido):**
  - **Causa:** todo interior ganha o marcador de saída por toque ("Interior return marker"), e na pista o toque levava de volta ao saguão (`TryExitInterior`). O Koh chega na pista sobre esse ponto (`HomeEntry`), então durante a contagem ele era mandado de volta ao saguão e a corrida nunca começava. O disco azul era também o "teleporte" visível na pista.
  - **Correção** (`Interiors.cs`): a pista não cria mais o marcador e `TryExitInterior` sai cedo com `InRaceCourse`. A volta ao saguão é só pela tela de resultados (`ReturnFromRace`).
  - Backup em `~/edits/orig/TowerGameController.Interiors.cs.bak`. Compilado; não testado em Play.

## 2026-11-26 — Koh v9/v10: assimetria do cabelo e contorno escuro (Codex)
- v9 elevou discretamente direita anatômica do cabelo (esquerda na vista frontal), seguindo referências originais e mantendo roupa/poses v8. Usuário também pediu pixels externos escuros; imagegen aplicou limpeza de borda em v10, preservando brancos internos.
- ArtExperiments/KohWalkHD/koh-teen-v10-dark-outline.png,1448x1086 RGBA12poses, walk-preview-v10.gif e consistency-v10.json. Brilho médio da borda alpha>=12836,33->31,24; pixels neutros claros1->0. Não afirmar ausência absoluta de resíduo translúcido nem fidelidade perfeita ao original. Inspeção em fundo escuro concluída. Versões intermediárias preservadas, runtime intacto.

## 2026-11-26 — Koh v11: junções dos braços e cores (Codex)
- Editada v10 via imagegen para limpar pixels brancos soltos entre manga/bracelete/luva, manter contorno escuro e brancos legítimos; mochila verde mais clara e camisa/mangas mais brancas.
- ArtExperiments/KohWalkHD/koh-teen-v11.png1448x1086 RGBA12poses; GIF/validação/prompt na mesma pasta. Alpha e12células conferidos e prévia em fundo escuro inspecionada; cabelo e roupa restantes preservados visualmente. Não afirmar ausência absoluta de pixels residuais. Nenhuma alteração runtime.

## 2026-11-26 — Koh v12: braceletes/botas/passada (Codex)
- Imagegen editou v11 com braceletes maiores no desenho da referência detalhada (couro marrom, placas claras e rebites), botas maiores e solicitação de apoios em trilhas separadas, mantendo cabelo e cores aprovados.
- ArtExperiments/KohWalkHD/koh-teen-v12.png1448x1086 RGBA12poses; GIF/JSON/prompt na mesma pasta. Alpha e12células verificados, prévia em fundo escuro inspecionada. Não afirmar anatomia/ciclo perfeitos; usuário avalia. Sem alteração runtime.

## 2026-11-26 - Pen (fliperama) com as falas originais; Dr. Hal escondido na parede
- **Pen** (falante 0x0E, aprendiz do Tonka na carpintaria; TOWN.BIN 0x5EB002–0x5EBCA0): o `PenConstructionStory` tinha falas inventadas ("Uma cidade precisa crescer antes de poder brincar...") e agora usa as do disco.
  - Progresso por `ConstructionUpgradeScore`: 0 = "Hi {name}, fancy seeing you here." / "The Boss will still not recognize me..."; 1 = "Did you bring some work again?"; 2 = "The other day, I was finally given work that I'm in charge of..."; 3+ = "You've been bringing us a lot of work lately..." e o sonho "I have a dream... amusement center".
  - Na conversa seguinte: "Before you know it, you're developing that warrior look..." e "I talked to you about my dream... It's going to cost {price}G...", com [Do you want me to pay for it?] / [You're right.] e depois [I'll hand you that money.] / [I don't have enough money.].
  - Com o dinheiro: "You're such a nice guy!... Where did you want to build it?", o plano é liberado (flag 0x12C9, `F_playland_build`), ele diz "Watch closely, Pen the Carpenter's at work!" e abre a tela da carpintaria para escolher o lote e pagar. Sem o dinheiro: "I thought so. It was too good to be true."
  - **Inferência:** o seletor nativo que escolhe qual entrada tocar não foi decodificado, então a ordem por progresso de obras é dedução. No original o próprio Pen escolhe o lote; aqui a escolha usa a tela do Tonka. Backup em `~/edits/orig/TowerGameController.Construction.cs.bak`.
- **Dr. Hal não aparecia:** a célula do catálogo (16, 11) fica dentro da parede/estante direita da sala capturada (piso livre em x 10–14, z 10–16). Ele era criado escondido na malha. Passou para (12, 11), em frente à estante do fundo (`TownResidentPlacementCatalog`).
  - O fluxo do Dr. Hal (`DrHal.cs`) está completo: apresentação, estante desabando, desejo de biblioteca (Ishtaria e depois Drácula), pedido da biblioteca, espera/desistência e biblioteca em obra.
  - A porta da casa continua sendo a de fachada (16, 98), escolhida por inferência.
- Compilado; não testado em Play.

## 2026-11-26 — Koh v12 aprovado: folha completa com oito direções (Codex)
- Usuário aprovouv12 e pediu completo com diagonais. Imagegen gerou páginas separadas idle/walk9x8 e run8x8, guiadas apenas pela v12. Atlas final ArtExperiments/KohWalkHD/FullSheet-v12/Koh-v12-full-8directions.png3264x1536,17x8células192px,136poses; quatro diagonais explícitas.
- Fontes, prompts completos, README, atlas-and-validation.json e GIFs walk/run na mesma pasta. Tools/pack_koh_directional_atlas.py detecta espaçamento real e empacota sem redesenhar/escalar, alinhandocabeçaX e baseline por direção/ação;136células e alpha conferidos, sem aviso de fonte na borda externa. Recorte uniforme inicial corrigido antes da entrega.
- CODE_INDEX regenerado. Nenhuma integração automática nem alteração de folha original/runtime; loader atual usa5linhas e exige adaptação separada para8. Sem Play. Anatomia/fluidez da geração ainda dependem de revisão visual, não garantidas por contagem.

## 2026-11-26 — Koh: reprodução parcial dentro do jogo corrigida (Codex)
- Usuário confirmou o problema DENTRO DO JOGO. Encontrado atlas antigo5linhas e tabelas4poses repetidas; novoatlas8direções estava separado. GIFs novos já percorriam8quadros completos, não eram o local relatado.
- Ativada v12 completa136poses em Resources/Reimagined/Tower/KohLocomotion.png3264x1536 e JSONrows8,rowByOctant[4,5,6,7,0,1,2,3],PPU160,pivôs96/16,rate8/10. Removidas tabelas de repetição de quatro poses. KohSpriteView recorta linhas dinâmicas e usa octant nas chamadas de movimento/level-up, mantendo índice retail de equipamento e seu espelhamento separado. AtlasRows global continua5 para ações/Classic. Backups em Validation/KohHD/Before8Directions.
- Compilação sem erros. Validate8Directions.cs passou544combinações com coluna EXATA1–8/9–16 e linha poroctante,136sprites, troca de estilo, ataque/lift/cache, oito direções do equipamento e level-up. Sem Play/PlayerPrefs. Console sem novos erros; avisoUAC0005 fora do escopo. Originalhash intacto. README atual Documentation/KohRedesignedLocomotion.md, índice regenerado. Não afirmar anatomia perfeita da arte nem validação numa partida.
- Graphify code-only atualizado:34fontes reextraídas,28.925nós/85.590arestas. SeisJSONs de dados com AST incompleto preservaram registros anteriores; scripts eval sem tipos não produziram símbolos. Grafo cobre código suportado, não todos os recursos do projeto.
- **Spritesheet Reimagined do Koh (conferência, nada alterado; o Clássico não foi tocado):**
  - `Resources/Reimagined/Tower/KohLocomotion.png/.json`, adicionados hoje fora desta sessão: 3264×1536, células de 192, 17 colunas × 8 linhas (direções). Colunas: parado (0), andar (1–8) e correr (9–16); 136 pivôs; `rowByOctant` [4,5,6,7,0,1,2,3]; walkRate 8, runRate 10.
  - No Editor a textura carrega inteira (importação com limite 4096, RGBA32) e passa em todas as validações de `KohSpriteView.LoadReimaginedLocomotion`.
  - Todos os ramos de parado/andar/correr (e a pose de subir de nível) passam por `LocomotionFrame`, que usa as 8 linhas e as 17 colunas.
  - Ainda são clássicos, porque a folha nova não tem esses quadros: ataque, levantar/carregar, empurrar, levar golpe, dormir, nadar/roupa de banho, comer, banho e bicicleta.
  - Na torre, entre um passo e outro (`IsMoving` falso), aparece a coluna 0 (parado).

## 2026-11-26 - Som de salvar, casa do Dr. Hal, Pen, bibliotecário, saída da Mia, diagnóstico do Blume
- **Salvar:** `RetailSfx.Restore` (0x702, o som de sucesso de recordes e prêmios) toca:
  - quando o jogo termina de salvar (`WriteCheckpoint`: fila nova ou "Substituir");
  - no botão "Salvar" do menu do elevador e na confirmação dele pelo teclado.

  O decomp não mostra som de salvar nas rotinas do cartão de memória.
- **Casa do Dr. Hal** (`TowerGameController.DrHalClutter.cs`, chamado em `AdoptInterior`; pedido do usuário, não é cenário original):
  - 4 estantes extras, feitas de primitivas com fileiras de livros, nas paredes laterais (x 10,25 e 14,75; z 12,0 e 13,4), com colisão (`_townBuildings`).
  - 4 pilhas de livros no chão, longe do Hal (12, 11), da porta (12,5, 15,5) e do corredor entre os dois.
  - Tudo some com a biblioteca construída (`StoryBuilding("library")`). A partir daí o Hal diz: "Um homem é tão importante quanto a mudança que ele traz ao mundo." / "Muito obrigado, {name}. Agora, preciso ir à lojinha comprar alguns móveis." (texto do usuário). Com a obra pendente, continua "You really are building a Library!".
- **Pen:** (20, 13) era dentro da parede direita da carpintaria. Agora fica em (13, 13), na frente do balcão (x 12–17, z 11–12).
- **Bibliotecário:** `library_keeper` (19, 10, atrás da mesa) aceita conversa a até 3,6 (`Town.cs`), através da mesa.
- **Mia** (`TowerGameController.MiaWalkOut.cs`): nas três despedidas dos encontros iniciais ("Well, I must be going.", "Well, I've got to go." e "Well, I've got to get going."), ela anda até a saída da sala (`HomeEntry`) quando o diálogo fecha e some ao chegar.
- **Blume do Roost:** a criação agora registra no console `[RoostBlume]` com o motivo quando não aparece (esperando o dia, sem prefab, falha no `SpawnActor`) e a posição quando aparece.
  - A fileira usada (z 108,5) é terra entre os canteiros (texturas: canteiros em z 107/109/111, terra em 106/108/110, caminho em x 85–86).
  - O dia avança antes de sair de casa (`Run.cs`), então a primeira volta da torre já basta.
- Compilado; não testado em Play.

## 2026-11-26 — Kewne:13retratos HD conforme HANDOFF (Codex)
- Gerados com imagegen integrado os13arquivos Kewne_variant0_frame0.png..Kewne_variant12_frame0.png,1024x1536RGBA, seguindo poses originais+Fon estilo no PROMPT.md de Kewne_reference. Base comum corrigida para remover aro inventado no olho; variantes2/9/10 tiveram gestos refinados. Variante12 espada verde/cabo roxo íntegros. São reconstruções de arte, não novas extrações nativas nem réplicas pixel a pixel.
- Tools/prepare_kewne_portraits.py valida13arquivos/alpha/bordas, aplica mesma escala0.978593 e enquadramento de centro/base, gera contato/relatório e instala com backups sem alterar metadados existentes. Arte/limpeza via imagegen; Pillow usado apenas para preparo técnico, validação e contato. Nenhuma camada separada de asas/cauda: retratos estáticos, opção prevista no HANDOFF.
- Finais em `_Redesigned assets/Portraits/Accepted/` e Assets/StreamingAssets/Media/Reimagined/Portraits/Dialogue. Fontes, prepared, backups, prompts completos, manifest de geração, contato JPG e ZIP em ArtExperiments/KewnePortraitSetHD. Manifesto Reimagined reconstruído no Editor.
- Validation/KewnePortraits/Validate.cs decodificou13PNG1024x1536, conferiu canto alpha e AssetMode de cada variante; Classic não acessa HD. Hashes prepared/Accepted/runtime coincidem. Classic0SHA256CB934417C4A435EBC1FFA85D70FEE11BD0CED1A6E63C54AA864E5D9CFCC4183C intacto. Compilação sem erros, sem Play/PlayerPrefs. CODE_INDEX regenerado.
- Conferida seleção por fala: FindDialoguePortrait usa sempre0para Kewne; não há cues por linha no código nem mapping factual encontrado no decomp. IDs IMG_BKEW_N/F0..FB só estabelecem numeração0–12. Sem inventar emoções/mapping: variante0é a usada atualmente, demais13assets disponíveis pelos nomes; vínculo exato permanece como pendência separada em HANDOFF. Pendência de geração de arte movida para Done recently.

## 2026-11-26 - Roost com volume e silhueta arredondada

- Refinado o gerador nativo `Tools/generate_roost_sprite.py`: superfícies elípticas com iluminação em faixas, chapéu com copa e aba curvas/sombra inferior, rosto e barba arredondados, braços e pernas com volume, suspensórios e fivelas guiados pelo retrato aceito. Roost é personagem customizado, não extração do original.
- Regenerado o atlas existente `Resources/Town/Residents/Retail/roost.png`; três vistas (lado espelhado, frente, costas), células64, pivô, escala e sequência preservados. Alteração de arte compartilhada pelo banco atual, sem nova malha3D nem mudança de quest.
- Backups e comparação antes/depois em `Validation/Roost/`. Validação PNG: transparência, três células sem cortes e pés na linha50. Unity configurou a view em objeto temporário inativo, atlas256x64 e PPU26.6667. Recompile sem erros e Console sem erros novos; nenhum Play/salvamento. Visual em partida fica para o usuário.
- **Retratos Reimagined trocados pela pasta Accepted** (pedido do usuário, 2026-11-26):
  - Os 216 retratos de `StreamingAssets/Media/Reimagined/Portraits/Dialogue` (com `.meta`) foram para `../Old Files/Portraits - Reimagined antes da troca (2026-11-26)/Dialogue/`.
  - Os 175 de `_Redesigned assets/Portraits/Accepted` foram copiados no lugar deles. Os `.meta` foram gerados pela Unity e o `media_overlay.txt` foi refeito (175 linhas de Dialogue).
  - **Saíram 43 que a Accepted não tem**, quase todos quadros de animação: `frame3` de Cherrl, Fur, Nico, Patty, Selfi, Vivian, Weedy e Miya; Cherrl v3 e v8 f4/f5; Ghosh v1 f2/f3; Nico v6 (base/closed/half); Vivian v1 f0–f3; `SelfiRetail`/`VivianRetail`; `GhoshSwimsuitHD`; `Koh.png`. Esses quadros agora caem no retrato clássico (fallback do `AssetMode`). Se fizerem falta, estão em Old Files.
  - **Entraram 2 novos:** `Jorda_variant0_frame4.png` e `Fur_variant2_frame02.png`. Este último tem nome fora do padrão (o jogo procura `Fur_variant2_frame2.png`), então não é usado do jeito que está.

## 2026-11-26 - Asas nos13retratosHD do Kewne

-13edições com imagegen sobre as poses aprovadas geraram3posições de asa por pose.39novosframes1–3 em Accepted e StreamingAssets/Media/Reimagined/Portraits/Dialogue;13frame0 e Classic preservados por hash. Inclui espada da variante12, expressões e mãos mantidas. Folhas geradas têm células menores que1024x1536; empacotamento técnico normaliza para esse canvas com resampling, sem alegar geração nativa nessa resolução.
- `Tools/prepare_kewne_wing_animation.py`: recorta células por retângulo principal para excluir pontas da célula vizinha, envelope/escala comuns e centro dourado/base alinhados; PNGalpha/GIF/ZIP/hash/relatórios em ArtExperiments/KewneWingAnimation. Desvio Y do centro dourado <3px entre frames.
- Novo partial `TowerGameController.KewnePortraits.cs`, branch em FindDialoguePortrait e StoryDialoguePortrait. Ciclo1,2,3,2 a140ms, unscaled, cache de3cels com último pronto durante streaming. Timings são autoria HD, não dados extraídos. Não altera seleção por fala (default0); mapping nativo segue pendente.
- Validação Editor sem Play/PlayerPrefs:39decodes1024x1536alpha,156seleções,13guardasClassic; `Validation/KewneWings/result.json`. Compile0erros, aviso UAC0005 preexistente no teste PipelineDisconnectedResponseTests. Console novo verificado. Graphify atualizado code-only (6JSONs grandes com AST incompleto preservados); índice regenerado. Não testado em partida.
- **Ajustes depois da troca de retratos:**
  - `Fur_variant2_frame02.png` virou `Fur_variant2_frame2.png` (com o `.meta`, mesmo GUID).
  - Voltaram de Old Files: `Cherrl_variant3_frame0` e `Vivian_variant1_frame0–3`.
  - `Ghoshvariant1_frame0.png` da Accepted é o Ghosh de sunga e entrou como `Ghosh_variant2_frame0.png`, o retrato `GhoshSwimsuitRetail`.
  - **Kewne:** os 39 retratos HD da Accepted (13 expressões × 3) entraram renumerados: frame1→0, frame2→1, frame3→2. `TowerGameController.KewnePortraits.cs` agora anima as asas em 3 quadros (0, 1, 2, 1, a cada 0,14 s), e o frame0 serve também como imagem parada.
  - `media_overlay.txt` refeito (207 retratos de Dialogue).

## 2026-11-26 - Pulunpa HD: spritesheet reduzida de teste

-9poses3×3 geradas com imagegen a partirROMframes0–8 (3fases×3ângulos), preservando verde/chifresclaros/péspequenos/cauda. Raw1280×1280 empacotado para1536×1536/células512 por Tools/prepare_pulunpa_hd_test.py, sem redesenho algorítmico. Arte/referências/prompt/PNG/GIF/comparação/relatório em ArtExperiments/PulunpaHD.
-9células validadas sem corte, escala comum, base464; cantosalpha<=1/255, resíduo subvisual de resampling em1quadro. SHA256ROM intacto. Proposta visual separada, sem instalar no jogo, sem C#/Play/PlayerPrefs. Não testada em partida. Índice regenerado.

## 2026-11-26 - Pulunpa HD: folha completa das ações do projeto

- Estilo do teste aprovado expandido com imagegen:9poses aprovadas reutilizadas+51novas=60poses-base ROM0–59, sete ações conforme ACTION_GROUPS do gerador comunitário (idle/walk/attack/magic/sleep/hit/defeated).5direções-fonte+3espelhos como MonsterTurnSpriteView, total168células384 em8064×3072. Não equivale a todos250frames/partes/paletas do banco bruto; cobre os7estados do personagem usados pelo jogo na paleta verde aprovada.
- Novo Tools/pack_pulunpa_hd_full.py preserva âncoraROM44,56 e movimentos nativos; atlas/JSON/60PNG512/7folhas/GIF/ZIP/prompts/relatórios em ArtExperiments/PulunpaHD/FullSheet-v1. Lote2 teve fundo corrigido por imagegen; fonte anterior preservada.
- Validação:168células sem corte,60poses,176entradas/ticks contraROM, SHAoriginal intacto; Unity decodificou atlas8064×3072alpha, compilação/Console sem erros novos. Sem Play/PlayerPrefs. Arte é experimento separado: runtime/originais não substituídos, sem teste em partida. Índice atualizado.

## 2026-11-26 - Expressões do Kewne por fala (original) e a mensagem importante como diálogo
- **Código de expressão no script:** `1C 02 NN` define o retrato do falante 02 (Kewne) como variante NN antes da fala, e a escolha vale até o fim do script (`01`).
- **Varredura dos dois discos** (lista em `scratchpad/kewne_lines.json`):
  - Variante 0: tutorial (DUNGEON.BIN 0x7D3BEA–0x7D45B6), encontro no portão (TOWN.BIN 0x2D9870–0x2DA2B1) e cabana de monstros (TOWN.BIN 0x6EFB03–0x6EFCD5).
  - **Cena final do Beldo** (DUNGEON.BIN 0x135E4C5–0x135ECF2), a única com várias expressões: 12 ("This man is my master…" até "…Soul Shooter!"), 4 ("Please avenge Guy"), 6 ("Woooo! … Lethal Soul Shooter!"), 5 ("You will regret your stupidity"), 7 ("Hmmm... I didn't die"), 8 ("looks like I am your master now!"), 9 ("I'm so sorry… I tricked you" até "Can you forgive me?"), 10 ("{name}!") e 11 ("Of course. I'm sorry… Good-bye.").
  - As variantes 1–3 não aparecem em nenhum script desses discos.
- **No remake:**
  - Portão, tutorial e cabana continuam na variante 0, como no original.
  - As três falas do Kewne na cena do Beldo do remake (texto do remake, não do disco) estavam **sem retrato**. Agora usam a expressão original do momento mais próximo: "Ainda estou do seu lado" = 9, "Esta é a Seraphim…" = 12, "Acabou…" = 11 (`DrawBeldoDialogue`).
- **Mensagem importante do Kewne** (`AddKewneFloorHint`, andares de item de missão): em vez de entrar no log, limpa o log (`_messageStack`) e abre a janela de diálogo do Kewne (tópico 9 do tutorial, `KewneImportantTopic`) com o retrato da variante 6 animado: "Ei, sinto cheiro de algo importante aqui! Fique atento!".
- Backups em `~/edits/orig/` (`Tutorial`, `Floor`, `Beldo`). Compilado; não testado em Play.

## 2026-11-26 - Pulunpa HD integrado somente ao redesigned

- Novo partial `MonsterTurnSpriteView.Reimagined.cs`: espécie21, sete ações/oito direções, seleção por pesos de ticks dentro do progresso da ação existente. Cadência antiga de idle/sono/derrota preservada. `AssetMode.Changed` alterna a apresentação dos atores existentes; outras espécies e sapo não carregam Pulunpa HD. Start preserva paleta atribuída.
- Atlas compacto `Resources/Reimagined/Monsters/HD/Pulunpa.png/.json`, 3840×2304,60poses únicas384px, mesma definição da folha aprovada. `Tools/install_pulunpa_hd.py` gera atlas/manifesto e recortes por pose com âncora comum. PPU324 ajustado ao renderer64PPU e piso fontey63; recortes evitam bounds transparentes sob os pés. Editor configurou mipmaps/Trilinear/Clamp/sRGB/RGBA32/não-legívelCPU, máximo4096. Originais/prefab não substituídos.
- `ActorSpriteDepth.shader` e include `AzureHdBodyHue.hlsl`: opt-in HD para filtragem e matiz verde→famílias rosa/azul/âmbar dos familiares. Defaults0 preservam demais atores. Matiz é aproximação artística, não remapeamento indexado exato; status/luz/dano/profundidade preservados.
- Validação Editor sem Play/PlayerPrefs:896seleções ponderadas,56ações/direções,8direções peloLateUpdate,4trocas de modo,4paletas,Start/espécie/sapo/status;6rendersGPU confirmaram cores/flash e alinhamentoClassic64–189px vsHD65–189px. Scripts/relatórios em Validation/PulunpaHD. Recompile/Console semerros novos, SHAoriginal intacto; houve aviso preexistente UAC0005 durante compilações intermediárias. Graphify code-only atualizado (6JSONs grandes comAST incompleto preservados), índice regenerado. Não testado em partida.
- Detalhes persistentes em Documentation/PulunpaRedesignedSprites.md.

## 2026-11-26 - Aura Bike HD como moto triciclo

- Gerada com imagegen uma proposta standalone em ArtExperiments/AuraBikeHD/AuraBike-trike-HD-v1.png: uma roda dianteira, duas traseiras (distante parcialmente oculta), azul/latão/couro, núcleo ciano inspirado no original. Usuário permitiu afastamento do modelo original. Referência recortada do atlas existente; prompt, preview e validação alpha/hash no mesmo diretório.
- PNG transparente sem cortes, fonte original intacta por SHA. Não integrada no runtime e sem novos scripts/alterações de gameplay; não houve Play/PlayerPrefs. Não é uma folha direcional completa.

## 2026-11-26 - Spritesheet do triciclo Aura Bike HD aprovado

- Imagegen gerou cinco vistas-base (N,NW,W,SW,S) com quatro fases de rodas/pneus, sempre referenciando a arte aprovada. Três direções opostas são espelhos técnicos: NE/E/SE. Total32quadros,20gerados+12espelhados, preservando três rodas, azul/latão/couro/núcleo ciano e ausência de piloto.
- `Tools/pack_aurabike_hd.py`: recorta folhas2×2, mantém a proporção da vista lateral (fonte larga), aplica escala uniforme comum e alinha centro/pneus na linha464. Folha2048×4096 em células512,32PNGs separados, idle/moving10FPS e recortes/pivôs emJSON, GIF de movimento/giro eZIP em `ArtExperiments/AuraBikeHD/SpriteSheet-v1/`. Brutos/prompts/rastreabilidade preservados; fases angulares noJSON são as solicitadas ao gerador, não uma medição3D.
- Silhueta varia<2% entre fases;32células/12espelhos/baseline/alpha/SHAdo desenho aprovado/ZIPCRC validados. PNG2048×4096alpha verificado comPillow; compilação/Console semerros novos. A avaliação de decodificação noUnity abortou pela guarda NoPlay, pois o proprietário estava emPlay; não foi feito teste em jogo nem alterado o estado/PlayerPrefs. Não houve instalação no runtime nem alteração de AuraBikeSpriteView; a folha/piloto ainda requer integração quando solicitada. Índice atualizado.

## 2026-11-26 - Variantes de cor dos monstros HD (uma folha, 4 ou mais cores)
- **Especificação e manual:** `Documentation/MonsterHDColorVariants.md`, citado no `AGENTS.md` (regras para artista e gerador, prompt complementar, passos por espécie).
- **Ferramenta `Tools/build_monster_hd_variants.py`:**
  - `ramps` acha as rampas da paleta que mudam entre inimigo, fogo, água e vento (`monster_palettes.json`) e descarta as que o sprite clássico não usa (`monster_XX.png` tem o índice no canal R).
  - `all` gera a máscara (R = rampa A, G = rampa B, por matiz/saturação, um pixel por região), as 4 LUTs 256×4 (luminância → cor da variante, no ponto em que a rampa inimiga tem essa luminância) e a prévia.
  - `custom` cria uma LUT a partir de uma rampa de cores qualquer.
- **Shader `AzureDreams/MonsterVariantRecolor`** (`Resources/Shaders`): troca a cor dos pixels da máscara pela rampa da variante, conservando o sombreado. A linha 0 da LUT é o topo do PNG, então v = 1 − (r + 0,5)/4.
- **Teste no PulunpaHD** (`ArtExperiments/PulunpaHD/variants/`): rampa A = índices 6–13 e 15 (o corpo inteiro e a cauda; chifres e garras ficam iguais), e a rampa B não é usada.
  - A renderização na GPU, pelo Editor, bate com a prévia em Python (diferença média de 2–3 em 255).
  - Também foi gerada a versão da folha completa de 8 direções e um exemplo de cor customizada ("shadow").
- **Falta:** ligar as folhas HD ao `MonsterTurnSpriteView` no Reimagined (item aberto no HANDOFF).

## 2026-11-26 - AuraBike tricicloHD instalado no Reimagined

- Overlay `Resources/Reimagined/Town/AuraBike/Bike.png/.json` usa32quadros aprovados,8direções/4fases, recortes e pivôs por quadro,280PPU. PNG2048×4096importado peloEditor comalpha/sRGB/mipmaps/Trilinear/Clamp/RGBA32/não-legívelCPU, limite4096.
- `AuraBikeSpriteView` aceita layoutHD mantendo defaults128px doClassic, mapeia direção6-octant para linhas doatlas, não espelha direçõesHDjá prontas; clipeidle primeira fase, moving10FPS. Reload emAssetMode.Changed, limpeza de sprites e Initialize idempotente; câmera cacheada fora doLoop. Propriedade_HdSprite usa filtragemHD já existente. Booster usa mesma arteHD mantendo velocidade/gameplay, Classic continuaBike/Booster originais. PilotoKoh/offsets existentes preservados.
- ValidaçãoEditor semPlay:80checks de direção/fase/idle/movimento/Classic/Booster/trocasmodo,32sprites,semrendererduplicado. Resultado Validation/AuraBikeHD/runtime-result.json, script ValidateRuntime.cs inclui importconfig. OriginalSHA intacto,metasgeradasEditor. Compile0erros (warningUAC0005preexistente durante recompilação),Console conferido. Não testado em partida; arteaprovada/folhadeexperimento preservadas. Índice/grafo atualizados.

## 2026-11-26 - Fim da cena da Wreath, cores exatas do Pulunpa HD, estantes do Dr. Hal
- **Prólogo:** a cena da chuva termina no grito da Wreath ("Aaaa, ......" / "Guy!") e no giro dela de costas (pedido do usuário). As 6 falas seguintes entre a tia e a Wreath, que existem no original, foram retiradas do array em `TowerGameController.Prologue.cs`.
- **Pulunpa HD no Reimagined:** a folha HD já estava ligada (`MonsterTurnSpriteView.Reimagined.cs`, Codex), mas as variantes usavam um giro de matiz aproximado. Agora usam a recoloração exata por rampa da paleta original.
  - Arquivos: `Resources/Reimagined/Monsters/HD/Pulunpa_VariantMask.png` (gerada pelo `build_monster_hd_variants.py all` a partir do próprio atlas do jogo; sRGB desligado, mipmaps como o atlas, RGBA32) e `Pulunpa_Lut_enemy|fire|water|wind.png`.
  - Código: `ActorSpriteDepth.shader` (passe URP) ganhou `AzHdVariantRecolor` com `_HdVariantRecolor`/`_HdVariantMask`/`_HdVariantLut`; `SetHdPaletteProperties` escolhe a LUT pelo `_paletteVariant`. Sem os arquivos, volta ao giro de matiz. O Clássico não muda.
  - Shader sem erro no Editor; prévia conferida (chifres e garras iguais, corpo sem resto de verde). Não testado em Play.
- **Dr. Hal:** as 4 estantes de primitivas nas paredes laterais saíram. No lugar, 4 colunas das próprias estantes de livros da casa: painéis planos com textura de livros na parede esquerda (x 9,5; colunas z 10–13, de 2–3 de altura, superfícies `page_149_clut_28672`, `page_22_clut_29442/29441`) copiados da malha do interior, girados para a porta e colocados na parede do fundo (z 9,03, x 10,5–14,5, por cima das janelas), com os materiais da sala (`AddHalBackWallBookcases`). As pilhas de livros no chão continuam, e tudo some com a biblioteca construída. Backup em `~/edits/orig/TowerGameController.DrHalClutter.cs.bak`. Conferido por render da malha; não testado em Play.

## 2026-11-26 - Prefabs de familiares quebrados (Blume do Roost não aparecia)
- **Causa:** o log `[RoostBlume] no Blume prefab.` levou a `Resources/Town/Retail/EggFamiliarPrefabs.asset`. 23 das 57 entradas apontavam para o prefab certo (GUID válido), mas com um fileID que não existe mais (os prefabs foram recriados). Entre elas: Hikewne, Dragon, Kid, Ifrit, Grineut, Griffon, Saber, Snowman, Ashra, Arachne, Battnel, Nyuel, Death, Clown, Univern, Unicorn, Metal, Block, U-Boat, Dreamin, Blume, Volcano e Manoeva. Isso afetava tudo o que usa `RegisteredMonsterPrefab`/`HatchedFamiliarPrefab`: familiares chocados, cabana, monstros de exposição e o Blume do Roost.
- **Correção:** cada entrada foi reapontada pelo Editor para a raiz do mesmo prefab (`SerializedObject`, sem trocar GUID). Validador: 0 quebradas; as vazias (índices 0 e 47–55) já eram vazias. Backup em `~/edits/orig/EggFamiliarPrefabs.asset.bak`.
- `MonsterPrefab` usava `RegisteredMonsterPrefab(...) ?? _creaturePrefab`; o `??` do C# não reconhece referência quebrada da Unity, então nunca caía no prefab genérico. Agora testa com o null da Unity.
- Compilado; não testado em Play.

## 2026-11-26 - Contato dos pneus da AuraBikeHD com o chão

- Evidência: AuraBikeHD tinha pivô inferior, mas recebia blob/silhueta genéricos de personagem; pneus nas diferentes alturas da perspectiva desenhada ficavam sem contato local. Sem mover root/gameplay, novo Rendering/AuraBikeGroundContact projeta2–3sombras suaves por quadro no terreno a partir dos pneus visíveis, usando raio da câmera (ortográfica/perspectiva). Pontos medidos na arte e registrados noJSONHD dos32frames; mesmafaseusa os mesmos pontos, espelhos correspondentes.
- AuraBikeSpriteView inicializa componente/câmera/sombra explicitamente e fornececontatos do quadro; ActorGroundShadow.ContactOverride suprime sombra genérica enquantoHDativo. Sombras são objetosirmãos (fora da varredura deActorSpriteDepth), recursos criados fora doLoop, cleanup noDestroy. Câmera/chão acompanhados semGetComponent/Camera.main noLoop. Fade por elevação impede sombra colada em salto; Classic/fonteinvisível/desativação restauramrota anterior. Reload ignora rendererdestruído.
- ValidadoEditor semPlay:1368projeções em8direções×4fases×3pitches×3yaws×2tiposcâmera, erro máximo0,0119934pixel, planoaltura0,012, fade em1unidade eClassic. Resultado Validation/AuraBikeHD/GroundContact/result.json; scriptValidate.cs. Primeiro teste precisou inicialização explícita da sombra noEditMode; limpeza deeventoEditor ajustada. Compilação0erros/Console conferido. Não houve teste visual em partida; pontos são aproximaçãoartística, não malha3D.
- Documentation/AuraBikeGroundContact.md explica mecanismo e limites. Índice eGraphifycode-only atualizados (6JSONs grandesASTincompleto preservados). ArtePNG/originais/colisões/velocidade intactos.

## 2026-11-26 - Óculos da Mia e passeio da Vivian (teatro, estágio 6)
- **Óculos da Mia:** quando o Ghosh os derruba, eles caem 2 tiles para a direita (+x) e 2 para cima na tela (−z), a pedido. O deslocamento fica em `SpawnMiaGlasses`, então vale também quando a cena é restaurada ao recarregar.
- **Texto do TOWN.BIN:** está em Shift-JIS de largura total (0x82 0x60 = "Ａ"), por isso uma busca ASCII não acha nada. Decodificador de apoio em `scratchpad/sjis_dump.py` (normalização NFKC; marca `57 xx` falante, `1C 0C NN` expressão, `19 02 1A` escolha, `FE 00` nome).
- **Passeio da Vivian refeito** (`TowerGameController.VivianWalk.cs`), conferido contra o original: o roteiro do teatro termina em "Sure, I've got nothing else to do. Let's go." e o passeio é outra cena, na rua (TOWN.BIN 0x6B88D0–0x6B8C61). O remake fazia tudo dentro do teatro e faltavam partes.
  - **Agora:** fade, Koh sai pela porta do teatro com a Vivian ao lado e os dois andam 2 casas.
  - **Escolha do Koh restaurada** (só a janela dele): [Vamos ao restaurante.] / [Quero te apresentar à minha mãe!]. Ela não existia no remake, e as duas opções levam à mesma fala.
  - "Prefiro dar uma volta lá fora...", mais 2,5 casas de caminhada, pausa, "Nossa... tinha esquecido como o céu é azul", o Ghosh chega andando e o resto do diálogo segue como antes.
  - **Expressão 3** em todas as falas da Vivian nessa cena: o original usa `1C 0C 03`, e o remake usava 2 e 0.
  - **Desfechos:** em "Dance de novo no teatro!", depois de "Eu... preciso... voltar...", ela volta andando até a porta do teatro e some, e a rota avança para o estágio 8 (a volta dela no bar), igual ao outro desfecho mas sem ir ao bar na hora. O passeio não se repete (pedido do usuário). "Vamos ao bar!" segue igual (estágio 8 e bar).
  - O trajeto exato não foi decodificado; as distâncias e as pausas são do remake.
  - Durante as caminhadas o controle fica preso (`_vivianWalkAnimating`, na lista de bloqueios do `Update`).
  - Backup em `~/edits/orig/TowerGameController.TownStories.cs.vivianwalk.bak`.
- Compilado; não testado em Play.

## 2026-11-26 - Templo2: paredes, pilares, rampas e alambrados

- Novo partialTowerGameController.TempleCollision: recupera suportes triangulares/gradientes e segmentos de parede comintervaloY interpolado da geometria capturada Interior_12_temple_2. AdicionaMeshCollider na adoção do interior e consultas reais do movimento cinemático; não basta físicaUnity paraeste controlador. Restriçãoporinterior,ambosmodos.
- Movement/RetailTown usam suportealcançável (até0,4acimadospés), colidemparedes/pilares sem móveisgenéricos do templo; rampas/alambrados mantêmaltura contínua. Pequenos espelhos internos da rampa tratados como transição, não paredão. Saída deborda elevada mantémaltura paraqueda.
- Descida pelogradiente escorrega2,5→7unid/s; subida normal, suporteamostrado/subpassos0,08, bloqueios/NPCs respeitados, reset ao chegarpiso/sair/saltar/carregarobjeto. ClearGenerated reseta estado. Reutiliza apresentação sentada do slidecassino; não é alegado scriptoriginal.
- Validation/TempleTwo:86rampas/80rails/29paredes-pilares incluindo12pilares em2alturas/112passossubida/30passosslide nasduasrampas atépiso,guard de uphill eMeshCollider; semPlay/PlayerPrefs. Compilou0erros,Consoleatual semerros. Houve erro temporário concorrente CS0111PlayVivianWalkScene fora doescopo, resolvido na edição paralela; não modificadosarquivosVivian. Documentação TempleTwoCollision.md,índice/grafo atualizados (6JSONsASTincompleto preexistentes preservados). Não testado na partida.

## 2026-11-26 — Aura Bike: banco sonoro original da cidade
- AuraBike usava seletor correto0x60A com WAV extraído do DUNGEON. Trocado para Town60A, extraído do banco2 da cidade: TOWN25B800/25C800, descritores SLUS8006E61C+24, confirmados pelo carregamento em sound_selection_g00648 e chamadas no movimento original.
- Tools/extract_retail_sfx.py aceita --scene town; recurso original dungeon preservado. Cadência/ganho atuais mantidos. Evidência e reprodução em Validation/AuraBikeAudio/source.md. Compilação sem erros; sem Play/teste auditivo na partida. CODE_INDEX regenerado. Mudança de recurso sem refatoração de classes/dependências C#.
- **Mia depois dos óculos** (pedido do usuário): nas duas respostas do fim da conversa em que ela recebe os óculos (TOWN.BIN 0x43E4C3–0x43EC16), ela vai andando até a porta e some (`MiaLeaveUntilTower`). Antes, só o ramo "Eu não estava ouvindo" fazia isso.
  - Ela fica fora até o Koh voltar da torre: a chave `story.mia.goneDay` guarda o dia, e enquanto `StoryDay` for o mesmo, `ShouldSpawnStoryResident` e `SpawnStoryResident` não a criam (biblioteca, cidade e piscina).
  - Compilado; não testado em Play.

## 2026-11-26 — Noise HD reduzido
- Imagegen gerou9poses/3vistas com referênciaROM23_Noise quadros0–8. ArtExperiments/NoiseHD contém raw, atlas1536×1536alpha/células512, individuais, GIF, preview, source/validationJSON e packing técnico local. Contorno escuro, paleta roxa/dourada, instrumento e olhos preservados como interpretaçãoHD.
- Inspeção em fundo cinza e limites/alinhamento automáticos passaram. Sem integração/runtime/Play; nenhuma classe ou asset original alterado. Folha entregue para revisão visual antes de expansão.

## 2026-11-26 - Pergaminho do Jorda, parede do templo 2, Koh parado no diálogo, moto quebra vasos, Nyuels, erro do Blume
- **Jorda (templo 2):** passa a vender o Restore Scroll / "Pergaminho de ressurreição" (tipo 5, id 4: revive um familiar desmaiado) no lugar do De-curse Scroll, a pedido. O preço continua 1000G: não achei o preço original do item nos dados extraídos. Em `TowerGameController.PriestBlessing.cs` (`TempleScrollId`, `BuyTempleScroll`); a bênção grátis de tirar maldição não mudou. Backup em `~/edits/orig/TowerGameController.PriestBlessing.cs.bak`.
- **Templo 2, parede da porta:** a malha capturada (`Interior_12_temple_2`) não tem a parede da frente; em z 30 só existem as pontas (x 8–9 e 37–38), e dava para sair andando além do tapete de saída (22,75, 29,5). `AddTempleFrontWall` (`TempleCollision.cs`) põe uma parede invisível de x 9 a 37, com 3 de altura, na colisão do templo (`_templeWalls`, usada por `TempleBlocks`). Backup em `~/edits/orig/TowerGameController.TempleCollision.cs.bak`.
- **Koh para de andar quando abre um diálogo** (`TowerGameController.DialogueHalt.cs`, chamado no início do `LateUpdate`): com diálogo de morador, de história, do Kewne, de objeto ou de visitante aberto, a animação de andar é parada (o `ActorLocomotionView` ficava preso em "andando") e o embalo do movimento é zerado.
- **Aura Bike quebra vasos** (`TowerGameController.AuraBikePots.cs`): antes de cada passo da moto, os vasos a até 0,6 do caminho (exceto o carregado) quebram com a mesma poeira e os cacos do arremesso, e a moto segue em vez de bater.
- **Nyuels da cidade:** `SpawnSilverTownNyuels` não cria mais os dois Nyuels da rua depois que a pista de corrida (`circuit`) está construída.
- **Erro do Blume do Roost** (NullReferenceException em `RetailTownHeight`): com os prefabs corrigidos o Blume aparece, mas a rotina dele continuava rodando entre áreas, com o mapa de alturas descarregado. Agora a rotina termina fora da cidade aberta, e `RetailTownHeight` devolve −128 se o mapa estiver vazio.
- Compilado; não testado em Play.

## 2026-11-26 — Noise HD completo aprovado
- Expandido estilo aprovado para55poses-base:9reutilizadas+46novas imagegen, sete ações do projeto em oito direções,120células384 noatlas5760×3072RGBA. Cinco vistas nativas e3espelhadas; JSON preserva seletores/ticks doNoise23. ArtExperiments/NoiseHD/FullSheet-v1 contém atlas/JSON/individuais512/folhasações/GIFs/ZIP/source-map/validation/pack.py/prompts.
- Inspeção revelou células nativas de impacto incompletas/vazias; reconstrução artística inferida explicitamente documentada para40,41,43,44,46,47,49,50,52,53. Lotes de impacto refeitos e direções laterais/traseiras corrigidas por nova geração. Recorte especial preserva extensão lateral da pose caída.
-55poses/120células/7ações/8direções/alpha/margens/hashoriginal/ZIPCRC validados. Compilação0erros; sem Play e sem instalação no runtime. Não há alteraçãoC# nem novos scriptsTools; packing local acompanha experimento. Variantes elementais futuras devem seguir Documentation/MonsterHDColorVariants.md.

## 2026-11-26 — Noise HD instalado apenas Reimagined
- AtlasNoise55poses384 +1padding3072×2688/288PPU em Resources/Reimagined/Monsters/HD comJSON7ações/8direções e recortes/pivôs. Tools/install_noise_hd.py preserva fontes e corrige escala/base59 doROM0. Classic continua próprio banco; guardasforma de sapo mantidas.
- MonsterTurnSpriteView.Reimagined generalizado porHdSpeciesName21/23, limiteslayout variáveis, recursosLUT por espécie e limpeza ao mudar espécie. Pulunpa testado carregando60frames e Noise56 ao alternar; sem reaproveitarframes errados.
- Noise usa2rampas contíguas distintas nos índices originais:roxo6–11,dourado2–5. build_monster_hd_variants.py separa essas rampas para gerar máscaraR/G e4LUTs; arquivosruntime instalados e importados. Uma única folha para todaspaletas. Documentation/MonsterHDColorVariants eHANDOFF atualizados.
- Editor semPlay:896seleções/56ações-direções/8LateUpdate/4modechanges/4paletas/guardas/espécies/apoio passaram.6rendersGPU mostramClassiccolorido/HD/enemy-fire-water-wind/flash. Primeira préviaClassic estava lendoatlasindexado comoRGB no teste; corrigido setup paraUseCommunityAtlas, repetido e passou. Importação/máscara/LUTconfig validada; compile0erros, warningUAC0005preexistente e históricoEditorStyles fora doescopo. Validation/NoiseHD eDocumentation/NoiseReimaginedSprites.md. Não testado empartida; impactoHD reconstruído é inferência herdada jádocumentada.
- **Blume do Roost flutuando e sem colisão:** o mapa de alturas (`MonsbaiyaHeights.bytes`) dá 0,5 para todo o campo de ervas (z 107–112), mas a malha da cidade capturada (`ad_model_town_min/Monsbaiya.obj`, mundo = (x+1)·64, y·64, (1−z)·64) é plana em 0 na fileira z 108,5, e o Blume ficava meio tile acima do chão. Agora a altura vem dessa malha (`RoostBlumeGroundY = 0`). Ele também passou a bloquear o Koh: um círculo de 0,35 entra em `TownPlayerPositionOpen` (`RoostBlumeBlocks`), e o Blume espera parado se o Koh estiver no caminho. Os colisores próprios do prefab continuam desligados, porque empurrariam o ator. Compilado; não testado em Play.

## 2026-11-26 — Blume HD estudo reduzido
- ArtExperiments/BlumeHD:9poses/3vistas geradas imagegen dosquadrosROM27_Blume0,1,2/4,5,6/8,9,10. Atlas1536×1536alpha/células512, individuais/GIF/preview/raw/prompt/sourcehash/validation/pack.py. Corpoverde/florcoral/amarelo separados cromaticamente para paletas futuras.
- Transparência/limites/base464 e inspeção cinza passaram; frente preserva7pétalas, apesar do texto do prompt ter citado6 por engano (nota corrigida noPROMPT). Sem integração/runtime e sem alterações originais. Proposta entregue para revisão antes de expansão.

## 2026-11-26 — Blume HD completo aprovado
-80poses-base(9reutilizadas+71novasimagegen),7ações/8direções/160células384,7680×3072RGBA; referênciasROM27_Blume/JSON. ArtExperiments/BlumeHD/FullSheet-v1:atlas/JSONtimings/individuais512/ações/GIFs/ZIP/prompts/source-map/validation/pack.py.
- Correção artística9células deimpacto para direções frontais/diagonais/laterais; partes/fechamentoflor em60–79 são interpretaçãoHD dequadrosparciais nativos, limitação explícita README. Fontehash preservada,80poses/160células/alpha/margens/ZIPCRC passaram, matriz visual conferida. Sem substituir assets/runtime; próximo passo apenas quando usuário pedir integração.
- Unity decodificou atlas7680×3072 semPlay; recompile0erros. Console contém MissingReferenceException deGameObject destruído(nativeObjectGetName,semstackdeprojeto,seq7392) durante trabalho paralelo; esta tarefa sóleuPNG/criouTexture2D devalidação e não criou/destruiuGameObjects. Não declararConsolelimpo.

## 2026-11-26 — Blume HD instalado no Reimagined
- OverlayBlume.png/.json em Resources/Reimagined/Monsters/HD:80poses384,3840×3072,240PPU,7ações/8direções; Tools/install_blume_hd.py usaorigem42,66/base71ROM0 para pivôs. HdSpeciesName inclui27; validaçãoquantidade dinâmica jáexistente. Classic/sapo efontesoriginais preservados; BlumeRoost usa mesmoSpawnActor species27.
- MáscaraR/G e4LUTs geradas, importadas e instaladas:corpoverde2–8/florcoral10–15, rampasseparadas explicitamentenogerador. Documentation/BlumeReimaginedSprites eMonsterHDColorVariants/HANDOFF/índice atualizados. MudançaC# é sólookup27, semnovasarestas/refatoração; grafo existente continuaaplicável.
- Editor semPlay:896seleções ponderadas/56ações-direções/8LateUpdate/4trocasmodo/4paletas/guardas/regressãoPulunpa aprovadas. Import3840×3072RGBA32/sRGB/mips/Trilinear/Clamp,nãolegívelCPU,máscaralinear/LUTsemips;6rendersGPUconfirmamClassicHD/4paletas/flash. Primeira importCLI excedeu30s, conclusão/importconfig confirmadas por repetição120s; testes passaram. Compilação0erros. Validation/BlumeHD contém scripts/resultados. Semteste empartida/save. Limitaçõesartísticas deimpacto herdadas dafolha aprovada permanecemdocumentadas.

## 2026-11-26 - Fliperama: porta das rebatidas, atendente original; correção dos óculos da Mia
- **Passagem para as rebatidas:** os tapetes azuis das duas salas ficam em x 15–16, z 16–17 (porta da esquerda da sala das toupeiras; na tela a esquerda é +X, porque a câmera dos interiores tem yaw 180) e em x 9–10, z 20–21 (volta, na sala de rebatidas). Os gatilhos de `TryArcadePassage` estavam um tile fora de cada tapete ((15,5, 17,5) e (8,5, 20,5)), então só o diálogo do atendente levava de uma sala à outra. Agora ficam nos centros dos tapetes ((15,5, 16,5) e (9,5, 20,5)).
- **Atendente original:** no roteiro das duas salas (TOWN.BIN 0x4B2059 e 0x4B4011) o atendente é o falante 0x2B = slot 43 = `F_act_setumeiin` ("explicador"). `arcade_attendant` passa a usar esse banco retail (`RetailResidentBanks`). Antes era o prefab `dar` sem banco, posicionado sem a altura do pé, e por isso afundava no chão.
- O atendente da sala das toupeiras ganhou uma célula fixa, (13, 17) em `TownResidentPlacementCatalog`, fora do tabuleiro (os buracos descem até y −1) e longe dos dois tapetes. A posição original (OSETDT) não foi decodificada.
- **Outros falantes da sala de rebatidas** (para referência, não alterados): Bet 0x31, visitante 0x1F (`nouhuko`) com o segredo do Bet, menina 0x3B (`miru`), menino 0x3C (`kiku`), e o comentário "Those two seem to really enjoy..." é do falante 0x3D (`narder`). No remake, o visitante diz as duas falas.
- **Óculos da Mia (correção):** "direita na tela" é −X nos interiores; o deslocamento passou de (+2, −2) para (−2, −2).
- Compilado; não testado em Play.

## 2026-11-26 — Kewne spriteHD estudo reduzido
-9quadros3vistas imagegen baseadosROM02_Kewne0,1,2/8,9,10/16,17,18 + retratoHDaprovado. Atlas1536RGBA/células512,frames/GIF/preview/raw/prompt/sourcehash/validation/pack emArtExperiments/KewneSpriteHD. Azul/dourado/asasverdeoliva preservados; semaura.
- Alpha/limites/alinhamentobase464 e inspeção cinza passaram. Sem integração/runtime/alteraçãooriginais; proposta para avaliar fidelidade e ciclo deasas antes deexpansão.

## 2026-11-26 - Selfi e o U-Boat (perseguição), sala de rebatidas
- **Resgate do U-Boat refeito** (`TowerGameController.SelfiUBoatChase.cs`), conferido contra o roteiro original (DUNGEON.BIN 0x7D2600–0x7D2A40): Koh "?" → "!!" → "!!!!!!" → "Woahhhhh...!" enquanto um U-Boat o persegue, depois "Oh!" → "Selfi!?" → "S...Selfi." quando a Selfi chega para ajudar, e "Puffy lips... Are you OK?" e a escolha. O remake mostrava a Selfi esperando e o U-Boat aparecendo parado ao lado dela.
  - **Agora:** a Selfi fica escondida. Ao pisar no ponto do encontro (andar 2), o U-Boat surge a 2 casas do Koh ("?"), avança uma casa a cada "!!" e "!!!!!!", e em "Woahhhhh...!" o Koh foge 2 casas com o U-Boat atrás. Antes de "Oh!", a Selfi entra correndo, lança uma magia (som 0x5xx `Spell`, efeito mágico, flash vermelho), e o U-Boat some.
  - As ações ficam entre as falas, por `PlayUBoatChaseBeat`, chamado em `AdvanceVisitorDialogue`. O controle fica preso durante cada ação (`_uBoatChaseBusy`).
  - Os comandos de movimento do original entre essas falas não foram decodificados: distâncias, tempos e a magia são do remake.
- **Rebatidas:**
  - O intervalo entre as bolas de tinta é 1,6× o da tabela original (`ArcadeBallSpacing`), dentro de cada rodada e entre rodadas, a pedido. Backup em `~/edits/orig/TowerGameController.Arcade.cs.bak`.
  - O atendente da sala de rebatidas estava na célula da cena (13, 11), atrás da mureta em x 16 e colado no balcão, fora da sala onde se joga. Foi para (17, 11) no catálogo, 4 casas para a esquerda da tela (+X), dentro da sala.
- Compilado; não testado em Play.

## 2026-11-26 — KewneHD folha completa aprovada
-100poses-base,7ações/8direções/272células384/13056×3072RGBA emArtExperiments/KewneSpriteHD/FullSheet-v1.9aprovadasreutilizadas; imagegen gerou demais ecorreções dedicadas diagonais/ataques/alpha. PNGs512/ações/JSONtimings/GIFs/ZIP/prompts/source-map/validation/pack.py preservados. FonteROM02Kewnehash intacta.
- Kewne tem grupospróprios: mapaexplícito idle/walk0–4,attack5/9/13/17/21,magic66–70,hit61–65,sleep/defeat71–75. Labels de açõesHD são mapeamento, não alegação de semântica literal de todoscallbacks. Desníveis eoutros especiais exigem mapping específico aointegrar.207–236extraçãoparcial recompostosartisticamente, escalaidle; README explícito.
- Alpha/margens100poses/272células eZIPCRC passaram, matrizvisual conferida. Runtime/retratos/originais intactos; eventual integração exigecompactar100poses eadaptarKewneSpriteView específico. Não houvePlay ou saves.
- ValidaçãoUnitydecode interrompida pela guardaNoPlay: proprietário estava emPlay. Não foi alterado estado; PNG/Pillow/ZIP validados, recompileup_to_date0erros. Não afirmar decodeUnity desta folha. Revisão visual emjogo não realizada.
- **Blume do Roost, MissingReferenceException:** o Blume era destruído na troca de área durante as esperas da rotina (0,6 s e 0,8 s). Agora a rotina confere o Blume e a área depois de cada espera.

## 2026-11-26 - Mia na piscina: volta até o Koh e caminhada juntos
- Roteiro original (TOWN.BIN 0x536A0A–0x536E39, Ghosh em 0x536E9D): há blocos de comando entre "Um, I'm going to go and get changed." e "How do you like my swimsuit?", e outros entre "I'm so excited." e o "Hey! {name}!" do Ghosh. Os opcodes de movimento não foram decodificados; o movimento segue a descrição do usuário.
- **Depois de se trocar,** a Mia volta pelo deck até o lado do Koh (`ChangePoolOutfit(..., returnTo: MiaBesideKoh())`, 1 casa para +X). Antes ela voltava ao ponto inicial.
- **Depois de "I'm so excited.",** os dois andam juntos (`PlayMiaPoolWalkTogether`): primeiro até o deck norte (z 15) e depois por ele para a esquerda da tela (+X) até x ≥ 22,5, com a Mia 1 casa à frente. Só então o Ghosh entra (`MiaPoolGhoshEntrance`, como antes). O controle fica preso por `_poolSceneAnimating`.
- O resto do evento não mudou. Backups em `~/edits/orig/TowerGameController.PoolEvents.cs.bak` e `TowerGameController.TownStoryServices.cs.miapool.bak`. Compilado; não testado em Play.


## 2026-11-26 — Kewne HD integrated only in Reimagined (Codex)

Approved100pose gameplay sheet installed compact3840x3840 in Resources/Reimagined/Monsters/HD/Kewne.png/json. Dedicated KewneSpriteView partial maps weighted8direction sequences for flight/attack/cast/hit/sleep, preserves town/carried/height lunge/status and frog renderer hiding; Classic and source atlases/prefab/portraits untouched. Body/feet registered against existing54PPU atlas, HD243PPU. Source species2 has identical64entry enemy/fire/water/wind CLUTs (installer assertion), so no artificial palette LUT. Height attacks reuse standard approved art with existing lunge; defeated sequence remains data because view has no defeat callback. Editor compile0errors/0warnings;100sprites,896weighted samples,48action-directions,8LateUpdates,4mode switches,4palettes,3height attacks and carry/status/town/hidden/species guards passed, noPlay/PlayerPrefs writes. Full docs Documentation/KewneRedesignedSprites.md, validation Validation/KewneHD/. In-game visual review remains with owner. Unrelated prior RoostBlume coroutine destroyed-object exception logged before validation; current Console ground truth0errors.


## 2026-11-26 — Troll HD armed/unarmed proposal (Codex)

Imagegen12pose reduced preview in ArtExperiments/TrollHD/Troll-HD-test-v1.png,4equipment rows(unarmed,curved sword,spiked hammer,bow) x3views(front,quarter,profile). References assembled from original extracted Troll action atlases; raw ROM22_Troll also inspected. Transparent alpha/12cell bounds validated. Body consistency is approximate at concept stage; lock anatomy between weapon rows before full animation expansion. Generated art proposal only, no runtime/Classic replacement or Unity code changes. README/reference/validation accompany asset.

## 2026-11-27 - Selfi: perguntas depois do U-Boat conferidas com o original
- Roteiro original das conversas na cidade depois do resgate (TOWN.BIN 0x2DE0A1–0x2DE7xx), comparado com `TowerGameController.SelfiStory.cs`:
  - **1ª pergunta ("Why is that, I wonder?"):** a resposta "You love me" termina no "Ha ha ha... Who me? Ha ha ha." (o remake acrescentava "I knew I shouldn't have asked you"; removido). "I have no idea" mantém as duas falas.
  - **2ª pergunta, "I have no idea":** no original (alvo 0x8001F5AD) ela emenda na mesma conversa "{name} doesn't understand my feelings... More mystery here.", e a visita seguinte é "Mr. {name}. You came to see me, right?". O remake dizia outra fala e deixava a tristeza para mais um dia (`SelfiMisunderstanding`). Agora vai direto para `SelfiVisitQuestion`; o estágio antigo continua tratado para saves que já estão nele.
  - **Expressões:** as perguntas usam a 2 (`1C 07 02`) e a declaração ("I must be in love..." até "I'm so embarrassed") a 4. O remake usava 0.
- Cada passo dessa rota (1ª pergunta, 2ª pergunta, "você veio me ver?", saudação final) só acontece num dia novo, ou seja, depois de ir à torre e voltar (`StoryNewDay`). No mesmo dia ela só tem as conversas soltas. O código que decide isso no original não foi decodificado.
- Backup em `~/edits/orig/TowerGameController.SelfiStory.cs.bak`. Compilado; não testado em Play.


## 2026-11-27 — Troll HD complete four-equipment art package (Codex)

Approved Troll expanded with built-in imagegen into200base poses(50each unarmed/sword/spiked hammer/bow),5painted views+3mirrors,320packed cels. Four3840x3072transparent sheets,200PNG512frames,7authored actions/8directions JSON,individualwalk/attack GIFs,all-actions GIF,preview/ZIP/prompts/raw8sources in ArtExperiments/TrollHD/FullSheet-v1/. Technical pack.py segments connected alpha runs and aligns body/feet; removes alpha<16generationresidue, keeps complete weapon silhouettes. Authored cycles use neutral recovery and hit-to-sleep defeat, not verbatim ROM sequences. Defaultenemycolours only; future22palette mask must separate greybody/orange families (generictoolmergesadjacentindices).320alpha cells/736sequenceentries/120mirrors/2sourcehashes/ZIPCRC passed; Unitydecoded4sheets withoutPlay; compilationup-to-date0errors/Console0newerrors. No runtime/Classic assets replaced. README documents scope and integration requirements.

## 2026-11-27 - Nico com ciúmes da Selfi (estágio 4): rota destravada
- **Problema:** `NicoSelfiEggConversation` (estágio `NicoAfterSelfiEgg` = 4) só acontecia dentro da casa da Nico, com `StoryDay >= 7` e com o ovo da Selfi já dado. Sem o ovo, a rota da Nico parava para sempre no estágio 4. A condição de dia 7 não tinha fonte.
- **Original:** a conversa (TOWN.BIN 0x2D257D, face 4) fica no roteiro da praça da fonte, ao lado da festa da fonte (0x2D220D) e da apresentação do violoncelista. "Is that right?" leva a duas páginas e termina. "Just a joke" ("Oh, I see.....") e "Heh heh" ("(Disgusting laugh.)") levam à variante "But still, I thought she's a girl...". O "......." é um bloco separado.
- **Agora:**
  - Com o ovo da Selfi (`SelfiGaveKohEgg`: `selfi.eggGranted` ou a flag 5211), num dia novo, a Nico aparece na praça e a conversa acontece lá ou na casa.
  - Sem o ovo, no estágio 4 a casa já mostra a primeira conversa de cultura e avança, então a rota não trava.
  - A condição de dia 7 saiu.
  - Os ramos das respostas seguem o original (`ReplyButStill`).
- Backups em `~/edits/orig/*.nicoegg.bak`. Compilado; não testado em Play.


## 2026-11-27 — Troll HD installed only in Redesigned/Reimagined (Codex)

Tools/install_troll_hd.py installs4compact3840x1920atlases(50poses each),7actions8directions,384PPU,trimmedflooranchors,4masks/16LUTs. Native species22body indices8,10,11,7,12 separated from orange4,5,9; neutralmetal/white/redmouth excluded by dedicated mask. MonsterTurnSpriteView HD cache now keys species+equipment assetname; UseEquipmentAtlas preserves Classic source and refreshes HD so Awake/enemyspawn/familiar changes all route correctly. Mode switch preserves equipment/palette; TrollEquipmentView caches view outside LateUpdate. Editor4480weighted/280action-facings/40LateUpdates/10modes/20palettes/5equipment transitions/status/defeat/frog and otherHDspecies checks passed;24GPUrenders(4equipment xClassic/default/fire/water/wind/flash) and24textureimports passed. Compile0errors, unrelatedexistingUAC0005warning; Console0newerrors. NoPlay/PlayerPrefs writes. Sourceart/prefab/Classic preserved; noauthoring regenerated. Documentation/TrollRedesignedSprites.md and Validation/TrollHD/ contain details/evidence. Owner should review visual in normal game.


## 2026-11-27 — Manoeva HD reduced preview (Codex)

Imagegen9poses based on extracted30_Manoeva native0–8,3views x3idlephases. ArtExperiments/ManoevaHD: raw1254sheet, finalaligned1536sheet/512cells/baseline464,individualPNGs/GIF/prompt/reference/README/validation. Two rawcels crossed nominalrowdivisions; recropped by verticalalpha groups percolumn before common-scale packing; no anatomy repainted.9bounds/alpha/base/sourcehash verified. No runtime/Classic asset modifications; generated visual interpretation for owner review before full expansion. Compilationup-to-date0errors.


## 2026-11-27 — Manoeva full HD art and Redesigned integration (Codex)

85baseposes(9approved+76newimagegen),208expandedcels/7actions8directions in ArtExperiments/ManoevaHD/FullSheet-v1; PNGs/JSON/GIF/prompts/sourceguides/ZIP. Native idle/walk/puddle ticks and body attack component groups retained; hitfullbodies reconstructed from sparseparts,magic reuses bodyattack,defeat authored hit-to-flatpuddle. Actual gameplay fade/alternateManoevaSFX and currentdisguisestate unchanged(noexistingvisualtargetswap). Tools/install_manoeva_hd.py installs85+5padding90sprites3840x3456/288PPU,matching original body centre/foot height using128pxClassicopaque bounds. Species30 added genericHDlookup. CustomRGBmask nativebody1–8/eyes9–13/accents14–15; shaders+Pythonpreview support thirdBregion,existingB0unchanged. Editor896weighted/56actionfacing/8LateUpdate/4mode/4palette/status/frog/species checks passed;6GPUrenders with Classic/HD bounds exactly92,98,167,199;24TrollGPUregression pixelerror0.85alpha/288sequence/sourcehash/ZIPCRCpassed. Compile0errors0warnings,Consolechecked separately; noPlay/PlayerPrefs. Classic/prefab/source preserved. Documentation/ManoevaRedesignedSprites.md and Validation/ManoevaHD/ evidence; in-game visual review by owner.


## 2026-11-27 — Cyclone HD generated and installed Redesigned (Codex)

No priorHDsheet existed; generated80poses with imagegen using extracted8nativeviews/commands. Art/raw/guides/prompts/GIF/ZIP ArtExperiments/CycloneHD/FullSheet-v1; installer Tools/install_cyclone_hd.py writes3840x3072/288PPU overlay/JSON/mask4LUTs. Species29HDlookup; attack spinOctant passed toHDframe selector; dash/SFX/12tickstretchfade preserved. Whirls share source sprites with pivot-transform compensation, rendererpreparationStart, no Sprite.Create perframe. Body-only originalramp2–15,eye/mint teeth excluded. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette/status/frog/species/48dashwind checks andretailstretchpassed;6GPUrender Classic/HD boundswithin1px.80alpha/sourcehash/ZIPCRCpassed. Compile0errors0warnings,Consolechecked; noPlay/PlayerPrefs. Docs Documentation/CycloneRedesignedSprites.md,evidence Validation/CycloneHD/. Ownerreviewingame.


## 2026-11-27 — Flame HD generated/installed Redesigned (Codex)

60imagegenposes based native06_Flame0–44,137–151;7states8directions. Art/raw/PNGs/GIF/ZIP/prompts in ArtExperiments/FlameHD/FullSheet-v1, installer Tools/install_flame_hd.py writes3840x2304/288PPUoverlayJSON/mask4LUTs. Species6HDlookup; originaldarkarmor/redscarf-shield/blueaccents preserved. Nativewalk/attack/guardticks,otherstatesholdidle/recoverexplicitfallbacks; separatefire/slash/effectbanks not regenerated. Actual16tickdefeatfade/prefab/Classic unchanged. Two nativepalettefamiliesblue2–5/red6–9,neutralarmor preserved. Editor896weighted/56actiondirection/8LateUpdate/4mode/4palette/status/frog/speciesguardpassed;6GPUrendersClassictoHDwithin1px.60alpha/hash/sequence/ZIPCRCpassed;compile0errors0warnings;noPlay/PlayerPrefs. Docs Documentation/FlameRedesignedSprites.md,evidence Validation/FlameHD/. Ownerin-gamevisualreview.


## 2026-11-27 — Baloon HD only Redesigned (Codex)
Imagegen85 body poses from native species25 ROM bank22429696. Tools/prepare_baloon_hd.py and install_baloon_hd.py produce compact3840x3456/90sprites(5padding),288PPU,7weighted states8directions. Curated attack/magic intermediates; partial hit120/123 reconstructed; side-on sleep uses correct-angle idle fallback and rear sleep corrected with spare back cels. Native gold2..7/red8..13 masks and4LUTs; dome spatial mask resolves gold/red highlight overlap. Lookup25 added in MonsterTurnSpriteView.Reimagined.cs; Classic/prefab/presenter untouched. Existing Baloon spin/drop/fade preserved. Editor896weighted/56action-directions/8LateUpdate/4modes/4palettes/86defeatticks and6GPU renders passed, frame0Classic/HDwithin1px.85alpha/bounds/320entries/90rects/sourceSHA/ZIPCRC recorded; compile0errors0warnings, Console0currenterrors. NoPlay/PlayerPrefs. Documentation/BaloonRedesignedSprites.md; ArtExperiments/BaloonHD/FullSheet-v1 art/GIF/ZIP/prompts; Validation/BaloonHD evidence. Graphify updated29216nodes/86165edges; preexisting6largeJSON AST failures preserved. Owner in-game visual review remains, no implementation pending.


## 2026-11-27 — Griffon HD only Redesigned (Codex)
Generated60poses with imagegen using extracted08_Griffon.png/.json. Tools/prepare_griffon_hd.py/install_griffon_hd.py/check_griffon_hd.py reproduce reference crops,3840x2304 atlas/60rects/288PPU,3CLUTregions(body1..6,red10..14,legs7..9),4LUTs and validationZIP. Native idle0/walk5/attack20; guard15 supplies complete casting body instead of detached/shared magic50 particles; sleep30 lacks local body pixels, so authored crouches match existing retail compressed-idle fallback. Hit135..144; existing actual16tickfade retained. Only runtimeC#change: species8 lookup in MonsterTurnSpriteView.Reimagined.cs. Actual currentClassic retail atlas128px/pivot16/64PPU; prefab/spawn collider preserved, no flight offset. Editor896weighted/56action-direction/8LateUpdate/4modes/4palettes/16fade ticks +6GPU passed, Classic/HDframe0boundswithin1px.60alpha/bounds/120sequenceentries/sourceSHA/ZIPCRC; compile0errors0warnings, Console0currenterrors. NoPlay/PlayerPrefs. Docs Documentation/GriffonRedesignedSprites.md, evidence Validation/GriffonHD, raw/frames/GIF/ZIP/prompts ArtExperiments/GriffonHD/FullSheet-v1. CODE_INDEX regenerated; Graphify incremental refresh preserves6preexistinglargeJSON AST failures. Owner in-game visual review remains, no manual setup needed.


## 2026-11-27 — Clown HD only Redesigned (Codex)
Imagegen70complete poses from native16_Clown and existing marker-filtered retail composition. Atlas3840x2688/70sprites/288PPU,7states8directions. Native idle/walk0,attack30 and magic35 curated3keyposes/view with original ticks; authored complete sleep/recoil where source has fragments, front casting110/112/114 corrected in batch2 after cropped first generation. PinkCLUT1 staging squares excluded through established retail builder. Native green2..8/blue9..15/pink17..27+30/31 mask3regions and4LUTs, explicit hue separation. Added species16 lookup in MonsterTurnSpriteView.Reimagined.cs, no prefab/collider/lift/fade or Classic changes. ActualClassic128cells/16pivot/64PPU used for registration, native raw96cells. Editor896weighted/56action-directions/8LateUpdate/4modes/4palettes/16fade ticks and6GPU passed; frame0Classic/HDwithin1px.70alpha/bounds/272entries/sourceSHA/ZIPCRC,compile0errors0warnings,Console0currenterrors,noPlay/PlayerPrefs. Tools/prepare_clown_hd.py/install_clown_hd.py/check_clown_hd.py; art/GIF/ZIP/prompts ArtExperiments/ClownHD/FullSheet-v1; docs Documentation/ClownRedesignedSprites.md; evidence Validation/ClownHD. CODE_INDEX regenerated, Graphify incremental refreshed keeping6preexistinglargeJSON AST failures. Owner visual review in game remains; no setup pending.


## 2026-11-27 — Arachne HD only Redesigned (Codex)
Generated90poses using imagegen based on12_Arachne local ROM bank21284864. Atlas3840x3456/90sprites/288PPU; lookup12 added to MonsterTurnSpriteView.Reimagined.cs. Native idle0/attack15, walk5 curated5/8steps with original ticks. Casting complete-body rotations(-60/0/60/180 references) reconstruct partial/shared native35; authored curled sleep/recoil. Four-stageHDdefeat(.5s) uses recoil/roll/curl before existing species12 AnimateFade+16ticks; defaultClassic/prefab/collider/lift untouched. Body bounds registered to actual retail128cells/16pivot/64PPU, raw96cells.3palettefamilies(jade3..7,olive8..15,violet19..23),4LUTs. Batch2 grouped21cels; explicit mapping and temporary unused-column segmentationpadding prevent dropped/misassigned frames; batch3 rearroll/sleep/hit. Technical tools prepare_arachne_hd.py/install_arachne_hd.py/check_arachne_hd.py. Editor896weighted/56action-directions/8LateUpdate/4modes/4palettes/31stageddefeatticks4collapseframes and6GPU passed,Classic/HDwithin1px.90alpha/bounds/264sequenceentries/sourceSHA/ZIPCRC; compile0errors0warnings,Console0currenterrors,noPlay/PlayerPrefs. Final fade validation samples just after30Hz boundaries to avoid float rounding, no runtime timer change. Art/GIF/ZIP/prompts ArtExperiments/ArachneHD/FullSheet-v1, docs Documentation/ArachneRedesignedSprites.md,evidence Validation/ArachneHD. CODE_INDEX regenerated,Graphify incremental refresh preserves6preexistinglargeJSONAST failures. Owner visual review remains, no setup pending.


## 2026-11-27 — Picket HD only Redesigned (Codex)
Imagegen75bodyposes based on32_Picket ROM bank23046144. Atlas3840x3072/80sprites(5duplicatepadding)/288PPU; lookup32 added MonsterTurnSpriteView.Reimagined.cs. Native idle0/walk5curated5of7localposes, attack15+40 asretaildefinition; shared/partial40 reach callbacks reconstructed complete2poses/view and reused as casting body instead of45detachedeffects. Sleep30 complete lying/curl, hit50 reconstructed recoil/view. Authored4stagecollapse(.5s) then existing species32 AnimateFade16ticks; theftAI/MP/itemstate/drop/prefab/collider/Classic untouched.3palettemasks(green1..7/coral8..12/gold24..28+30/31),4LUTs; warm face highlights assigned coral rather than bulb gold. ActualClassic128cells/16pivot/64PPU, raw96cells. Editor896weighted/56action-directions/8LateUpdate/4modes/4palettes/31stageddefeatticks4collapseframes and6GPU passed,Classicwithin1px.75alpha/bounds/320entries/sourceSHA/ZIPCRC;compile0errors0warnings,Console0currenterrors,noPlay/PlayerPrefs. Tools/prepare_picket_hd.py/install_picket_hd.py/check_picket_hd.py, art/GIF/ZIP/prompts ArtExperiments/PicketHD/FullSheet-v1, docs Documentation/PicketRedesignedSprites.md,evidence Validation/PicketHD. CODE_INDEX regenerated,Graphify refresh keeps6preexistinglargeJSONAST failures. Ownervisualreview remains,no setup pending.


## 2026-11-27 — Viper HD only Redesigned (Codex)
Imagegen75bodyposes based on36_Viper ROM bank23398400,atlas3840x3072/80sprites(5duplicatepadding)/288PPU. Lookup36 added MonsterTurnSpriteView.Reimagined.cs, Classic/prefab/collider/poison/egg pickup-drop untouched. Native idle0/walk5/attack15 weightedcommands retained. Shared/partial coil36..40/hold41..45 reconstructed complete charge/sleep based on native anatomy+coil50; this HDcasting body intentionallycoils instead of retail25attackbody. Complete recoil71..75 reconstructed. Authored4stagecollapse(.5s) before existing species36AnimateFade16ticks. ActualClassic128cells/16pivot/64PPU,raw96cells.3paletteregions emerald9..14/red5..8/tan2..4 and4LUTs; no runtime per-frame allocations added. Editor896weighted/56action-directions/8LateUpdate/4modes/4palettes/31stagedticks4collapseframes +6GPU passed,Classicwithin1px.75alpha/bounds/232entries/sourceSHA/ZIPCRC;compile0errors0warnings,Console0currenterrors,noPlay/PlayerPrefs. Tools/prepare_viper_hd.py/install_viper_hd.py/check_viper_hd.py; ArtExperiments/ViperHD/FullSheet-v1 art/GIF/ZIP/prompts; Documentation/ViperRedesignedSprites.md; Validation/ViperHD evidence. CODE_INDEX regenerated,Graphify incremental refresh preserves6preexistinglargeJSONAST failures. Ownervisualreview remains,no setup pending.


## 2026-11-27 — Block HD Reimagined

Species20 (0x14). Seventy complete body poses generated with imagegen from extracted `20_Block.png/.json`; five native views plus three mirrors give eight directions. Seven actions retain the native weighted ticks: idle, walk, attack, guard/casting, sleep, recoil, defeat. The original captures for sleep/recoil are partial: complete lowered sleeping and recoil bodies are artistic reconstructions, not newly extracted frames. Batch2 generation grouped phases in rows, corrected explicitly in the packer.

Installed only under `Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Block`: 3840x2688 atlas,70 trimmed rectangles,288PPU, mask and four native CLUT LUTs. Body uses indices2..12; pink-red eye uses13..15. `MonsterTurnSpriteView.Reimagined.cs` species lookup selects these through AssetMode. No prefab/collider/gameplay edits. Classic source files retained. Existing sixteen-tick fade presentation remains unchanged.

Tools: `Tools/prepare_block_hd.py`, `install_block_hd.py`, `check_block_hd.py`. Source references, raw generations, individual frames, JSON, GIF, prompts and delivery ZIP in `ArtExperiments/BlockHD/FullSheet-v1/`.

Validation in Editor without Play or saved settings:70sprites,896 weighted samples,56 action/direction presentations,8 LateUpdate facings,4 mode switches,4palettes, frog/species guards;16 fade ticks;6GPU renders. Classic/HD bounds agree within1pixel. Compilation zero errors/warnings. Technical alpha/bounds/ZIP CRC checks recorded in validation.json. Visual review during gameplay remains with owner.

Console check: groundTruth reports zero current errors/warnings. Historical UnityConnect token-exchange errors7420/7421 are Editor service authentication failures, unrelated to Block rendering. No Play test was performed.


## 2026-11-27 — Glacier HD Reimagined
# Glacier HD — Redesigned

Species42 (0x2A). Original source `../extracted_assets/rom_monster_sprites/42_Glacier.png/.json`, bank23926784; retail action definition `Tools/build_retail_monster_actions.py` ActionSet Glacier0/5/15/20/35.75 imagegen body poses, five source directions plus three mirrors. Native walk/idle/sleep commands and weighted ticks retained. The source omits61shared parts; attack and casting command captures contain missing/partial bodies, so these HD full-body claw poses are authored reconstructions guided by the native idle silhouette. Hit recoil is authored; defeat combines recoil/lowered sleep while the actual presenter retains default16tickfade.

Atlas3840x3072,384cells,80rectangles (75poses+5unusedpadding),288PPU. Generation batches1/2 grouped directions into columns; packer explicitly transposes phases to map native sequence IDs. GIF, individual512PNGs, raw images, references, prompts, JSON and ZIP in this folder. Tools `prepare_glacier_hd.py`, `install_glacier_hd.py`, `check_glacier_hd.py` reproduce technical packing/checks.

Installed through species42 lookup in `MonsterTurnSpriteView.Reimagined.cs`, assets under `Resources/Reimagined/Monsters/HD/Glacier`. Body/ice mask follows native CLUT5..15, orange belly1..4, neutral highlights retained; four LUTs enemy/fire/water/wind. Classic atlas/prefab/collider/AI/ice-wall spawning preserved. Casting animates the monster; the spawned ice wall is a separate object and unchanged.

Validation: see `Validation/GlacierHD` runtime/GPU/fade results. Editor-only, no Play and no persistent AssetMode settings. Gameplay visual review remains with owner.

Validation completed:896weighted/56action-directions/8LateUpdate/4mode switches/4palettes/frog-species guards,16fade ticks and6GPU renders passed.75alpha/bounds,80rectangles,208sequence entries andZIPCRC passed. Classic/HD rendered bounds within1pixel after2.4%height/2.4%width/0.4nativepixel horizontal calibration; original files preserved. Compilation and current Console zero errors/warnings. Graphify updated29310nodes/86377edges; six existing JSON extraction failures retained. No Play test.


## 2026-11-27 — Death HD Reimagined
# Death HD — Redesigned

Species15 (0x0F). Authority: extracted `15_Death.png/.json`,112pxsourcecells,bank21549056; retail definition `Tools/build_retail_monster_actions.py` ActionSet Death0/0/(20,25)/40/10. Original capture omits416shared parts. HD uses75complete bodyposes (80runtime rectangles including5unusedpadding),8directions from5views+3mirrors,7actions. Idle retains native weightedticks. Locomotion,scythe attack,casting,sleep,recoil are authored reconstructions guided by the complete original idle silhouette; they are not newly extracted complete native frames. Original retail walk reuses idle; HD uses two restrained leg poses. Durations recorded in source-map.json.

Imagegen rawbatches grouped views incolumns; packer transposes them explicitly. Batch0rear-left erroneously faced forward; correctly oriented windup/recovery frombatch1 replace its idle/walk cels. Narrow redarmored figure,curvedhelmet,goldenorbs,silvercrescent scythe retained. Body width calibrated+3%, horizontal-.2nativepixel to match rendered Classic silhouette.

Reimagined-only atlas3840x3072/384cells/288PPU under `Resources/Reimagined/Monsters/HD/Death`, selected via species15lookup in `MonsterTurnSpriteView.Reimagined.cs`. Three palette regions: redCLUT2..6, bronze7..10,gold23..26; neutralsilver stays. Enemy/fire/water/wind LUTs use extracted palette data. Classic assets/prefab/collider/AI/gameplay remain unchanged. Default16tickfade preserved.

Tools: `prepare_death_hd.py`, `install_death_hd.py`, `check_death_hd.py`. Rawart/reference/prompts/75individuals/GIF/atlasJSON/ZIP in `ArtExperiments/DeathHD/FullSheet-v1`. Runtime/GPU/fade evidence in `Validation/DeathHD`. Editor-only; noPlay or persistent setting changes. Owner visualreview during gameplay remains.

Validation completed:75alpha/bounds,80rectangles,144sequence entries,896weighted/56action-directions/8LateUpdate/4modes/4palettes/frog-species guards,16fade ticks,6GPUrenders passed. Final Classic/HD bounds [93,65,164,224]/[93,66,164,224], within1pixel. Final calibration width+3%,height+1%,x-.2nativepixel,baseline+.4nativepixel. Compile0errors/warnings; noPlay. Codeindex andGraphify updated29324nodes/86407edges; six preexistingJSON extraction failures retained.


## 2026-11-27 — Grineut HD Reimagined
# Grineut HD — Redesigned

Species7 (0x07). Native reference `../extracted_assets/rom_monster_sprites/07_Grineut.png/.json`,96pxsourcecells,bank20844544. Retail action definition `Tools/build_retail_monster_actions.py`: Grineut0/5/(15)/50/30, magic_body0. The extracted bank omits511sharedparts. HD75complete poses follow25nativewalkposes and15attack/guardposes; firsttwo attack phases follow55/56 etc plus curated third57 etc. Idle/walk preserve native frames and ticks. Casting/sleep/recoil are authored complete-body poses guided by the original, not newly extracted frames. Attack uses a frontleg kick witharmscrossed. Five nativeviews plus3mirrors yield8directions. Batch1/2 explicitly transpose directioncolumns into poseIDs; no framefragment runtime.

Installed atlas3840x3072/384cells/288PPU,80rectangles (75poses+5unusedpadding) at `Resources/Reimagined/Monsters/HD/Grineut`, selected by species7lookup in `MonsterTurnSpriteView.Reimagined.cs`. Three native CLUTregions: tan torso17..22, burgundymane10..14, greenhindquarters23..25. Mask excludes low-saturationclaws and protects torso from overlapping red/greenhighlightclassification. Four LUTs enemy/fire/water/wind follow extracted palette data. Classic/prefab/collider/AI/movement/default16tickfade preserved.

Tools `prepare_grineut_hd.py`, `install_grineut_hd.py`, `check_grineut_hd.py`. Rawart/reference/prompts/75individualPNGs/GIF/atlasJSON/ZIP in `ArtExperiments/GrineutHD/FullSheet-v1`. Editor-only validation evidence in `Validation/GrineutHD`:896weighted/56action-directions/8LateUpdate/4mode switches/4palettes/frog-species guards,16fade ticks,6GPUrenders passed. Classic/HD bounds[103,55,154,181]/[104,56,153,180],within1pixel. Compilation zeroerrors/warnings. No Play or persistentsettings changed; owner visualreview in game remains.


## 2026-11-27 — Metal HD Reimagined
# Metal HD — Redesigned

Species19 (0x13). Original reference `../extracted_assets/rom_monster_sprites/19_Metal.png/.json`,112pxsourcecells,bank21901312; retail action definition `Tools/build_retail_monster_actions.py` Metal0/5/(15)/40/10. Sourcecapture omits386sharedparts.75complete HDbodyposes use25idle/walkposes,15nativeattackposes plus10casting/15sleep/10recoil reconstructions. Native walk/attack weightedticks retained. Native idle frames1/2 (and equivalentotherdirections) alias the fullidlepose0 while preserving native timing. Casting/sleep/recoil are artistic complete-body reconstructions guided by original silhouette, not newROMextractions.

Five originalviews plus3mirrors give8directions,7states. Batch0followssource directionrows; batches1/2 are explicitlytransposed fromdirectioncolumns. Atlas3840x3072/384cells/288PPU with80rectangles(75poses+5unusedpadding). Heightcalibrated+1.2% to match opaqueClassicrender; defaultbottompivot registration retained. Paddingusespose0.

Installed only under `Resources/Reimagined/Monsters/HD/Metal`, species19lookup `MonsterTurnSpriteView.Reimagined.cs`, AssetMode loader. Native bodyCLUT2..12 pluscyanface15, neutralhighlight1; oneenemy sheet,mask,fourCLUTLUTs. Classic/prefab/collider/AI/metaliteminteractions/default16tickfade preserved. Unsupported-species diagnostic now uses18 because19is supported.

Tools `prepare_metal_hd.py`, `install_metal_hd.py`, `check_metal_hd.py`. Rawart/references/prompts/75individualPNGs/GIF/atlasJSON/ZIP in `ArtExperiments/MetalHD/FullSheet-v1`; Editor evidence `Validation/MetalHD`.896weighted/56action-directions/8LateUpdate/4modes/4palettes/frog-speciesguards,16fade ticks,6GPUrenderspassed. Classic/HD bounds[88,60,169,201]/[89,61,168,200],within1pixel. Compilation0errors/warnings. NoPlay orpersistedsettings; owner visualreviewin game remains.


## 2026-11-27 — Mandara HD Reimagined
# Mandara HD — Redesigned

Requested as Madara; original species39 (0x27) is Mandara. Source `../extracted_assets/rom_monster_sprites/39_Mandara.png/.json`,96pxsourcecells,bank23662592; retail definition `Tools/build_retail_monster_actions.py` Mandara0/5/(15)/35/25,magic_body30. Sourcecapture omits468sharedparts.75complete HDbodyposes:25idle/walk,15attack/guard,10cast,15sleep,10recoil. Nativewalk timingretained; nativeidle1/2aliascompleteidle0, neutralwalk15/20/25/30/35aliasdirectionidle. Attackaddsinitialguard pose40/43/etc before native41/42. Cast/sleep/recoil are fullbody artisticreconstructions guided byoriginal,not newnativeextractions.

5nativeviews+3mirrors,8directions,7states. Batch0directionrows; otherbatches transposecolumns. Rearcast/rest generation swapped equipmenthands: packer reuses correctlyoriented approvedrearbody cels instead, restscaledlower. Sphericalred/goldbody,hookstaff/right,blue/goldshield/left preserved. Runtimeatlas3840x3072/384cells/288PPU,80rectangles(75poses+5unusedpadding),installedonlyunder `Resources/Reimagined/Monsters/HD/Mandara`. Species39lookup `MonsterTurnSpriteView.Reimagined.cs`,AssetMode. Maskregions nativeCLUTred10..14,gold2..8,blue18..24. Shieldcentre sharesgoldramp asHDcolourfamily approximation; nativealternative tan26..30 not separatelymasked. Four nativevariantLUTs fromoneenemyart.

Classic/prefab/collider/AI/confusionspin unchanged. Native `MonsterDefeatPresenter` FlashFade6flash+8fade ticks retained; noBeginDefeat during nativeFlashFade, so authoreddefeatedsequence is available butnotplayedbythatpresenter. Validationassertsexactbrightness for14ticks and correctspecies39. Tools `prepare_mandara_hd.py`, `install_mandara_hd.py`, `check_mandara_hd.py`; raw/reference/prompts/individuals/GIF/atlasJSON/ZIPin `ArtExperiments/MandaraHD/FullSheet-v1`; Editorevidencein `Validation/MandaraHD`. NoPlay/persistedsettings; ownervisualreviewingame remains.

Validationpassed:75alpha/bounds,80rectangles,896weighted/56action-directions/8LateUpdate/4modes/4palettes/frog-speciesguards,14FlashFadeticks(6flash+8fade),6GPUrenders. Classic/HD bounds[76,58,184,194]/[76,58,184,193],within1pixel. Compile0errors/warnings; currentConsolecheckedseparately. NoPlay. Codeindex/Graphifyupdated; sixexistingJSONASTfailuresretained.


## 2026-11-27 — Garuda HD Reimagined
# Garuda HD — Redesigned

Species41 (0x29). Original `../extracted_assets/rom_monster_sprites/41_Garuda.png/.json`,112pxsourcecells,bank23838720,389omittedsharedparts. Retail action definition `Tools/build_retail_monster_actions.py`: Garuda0/5/(15)/55/35,magic_body45.75complete HDbodyposes:25idle/wingflap,15attack/guard,10authoredcast,15native sleep-body poses156..178withchain,10authoredrecoil. Idle/walk/sleep nativeweightedtimingretained; attackaddsinitialguard25etc before27/28. Cast/recoil are completebody artistic reconstructions,not newlyextractednativeframes.

5sourceviews+3mirrors=>8directions,7states. Batch0directionrows,otherbatches transposedcolumns. Misfacingrear-leftattack uses correctlyoriented castingrearview cels; rear-leftsleepphase172usesfirstcomplete rearrestpose. This rearattackcuration retains pinktip; otherattackviews usegreentip. Sleepincludes chain/greenanchor fromoriginalcapture. Greenattack/anchor is fixedartaccent (native26..31 not separatelymapped), while three masks mapbody2..7,wings/beak12..14,pinktip8..11. Pinkmaskreserved forlower20% to avoid recolouringpurplebodyhighlights. Four nativeenemy/fire/water/windLUTs; this shared greenaccent limitation is explicit.

Runtimeatlas3840x3072/384cells/288PPU,80rectangles(75poses+5unusedpadding),only `Resources/Reimagined/Monsters/HD/Garuda`, species41lookup `MonsterTurnSpriteView.Reimagined.cs` through AssetMode. Classic retailatlas2560x640/128cells,bottom16pxpivot preserved; native112cellsareseparateextractiongeometry. AIabduction/liftability/collider/prefab/default16tickfade unchanged.

Tools `prepare_garuda_hd.py`, `install_garuda_hd.py`, `check_garuda_hd.py`; raw/reference/prompts/75individualPNGs/GIF/atlasJSON/ZIPin `ArtExperiments/GarudaHD/FullSheet-v1`. Editor evidence `Validation/GarudaHD`:896weighted/56action-directions/8LateUpdate/4modes/4palettes/frog-speciesguards,16fade ticks,6GPUrenderspassed. Classic/HD bounds[71,60,187,186]/[71,60,186,186],within1pixel. Compile0errors/warnings. NoPlay orpersistedsettings; owner visualreviewingame remains.

Import recovery: initial asynchronous Editor refresh overlapped mask regeneration and logged two transient read/import errors. Final `Validation/GarudaHD/Recovery.cs` force-reimported and decoded all6textures; GPU6renders rerunpassed afterwards. Console historical entries were notcleared; no newerror aftercursor7425. This supersedes any inference that currentConsolecount alone is zero. Graphifyupdated29380nodes/86527edges, sixpreexistingJSONASTfailuresretained.


## 2026-11-27 — Zu HD Reimagined
# Zu HD — Redesigned

Species38 (0x26). Original `../extracted_assets/rom_monster_sprites/38_Zu.png/.json`,96pxsourcecells,origin26/40,bank23574528,121omittedsharedparts. Retaildefinition `Tools/build_retail_monster_actions.py`: Zu0/5/(15)/30/10.75complete HDposes:25idle/hover,15attack,10authoredcasting,15authoredsleep/slump,10authoredrecoil. Idle/walk retainnative timing; nativeattack25/29/etc aliases directionidle, otherthreeattackposes preserveframes/ticks. Cast/sleep/recoil reconstructcompletebody because sourcecommands include missing/sharedparts. These are artistic reconstructions,not newcompleteROMextractions.

5sourceviews+3mirrors,8directions,7actions. Batch0directionrows; otherbatches transposecolumns. Rear-leftattackface incorrectly generated side-on: curatedcorrectrearcastingposes replace38/39/40. Bluehead,goldmane,redtinyeyes,creamwingtips andthinblue/goldtufttail retained. Nativepaletteramps blue11..15,gold8..10,eyes6..7,neutralcream1..5. Mask+fourLUTs fromoneenemyart. Atlas3840x3072/384cells/288PPU,80rectangles(75poses+5unusedpadding),only `Resources/Reimagined/Monsters/HD/Zu`, selectedvia species38 in `MonsterTurnSpriteView.Reimagined.cs`/AssetMode.

Existing AnimateFade calls BeginDefeat, so HDdefeatedsequence has4distinctcuratedstages [recoil0,recoil1,slump0,slump2],.5seconds,then16nativefade ticks.31tickEditorvalidation assertsall4frames,HDthroughout,noearlyfade,brightness.25. Classic/prefab/collider/paralysisAI/movement/status unchanged.

Editor validation `Validation/ZuHD`:896weighted/56action-directions/8LateUpdate/4modes/4palettes/frog-speciesguards,31defeatticks,6GPUrenderspassed. Native anchorvalidation readsClassicfirstcell alpha bottom113 vs pivot112; floatingtail extends1nativepixelbelowpivot. Genericground-foot assertion was inappropriate and replacedbyactualnativeanchorcomparison. Classic/HD bounds[91,38,167,121]/[92,39,166,120],within1pixel. Compile0errors/warnings. NoPlay/persistedsettings; ownervisualreviewingameremains.

Tools `prepare_zu_hd.py`, `install_zu_hd.py`, `check_zu_hd.py`; raw/reference/prompts/75individualPNGs/GIF/atlasJSON/ZIPin `ArtExperiments/ZuHD/FullSheet-v1`. Codeindex/Graphifyupdated; sixexistingJSONASTfailuresretained.

## 2026-11-27 — Unicorn HD Reimagined
# Unicorn HD — Redesigned

Species18 (0x12), original `../extracted_assets/rom_monster_sprites/18_Unicorn.png/.json`,96px source cells, origin35/49, bank21813248,473 omitted/shared parts. Classic `Monsters/RetailActions/monster_12.png` retained. This species is the small green segmented imp with tall conical horn, blue brim/wing arms/boots and curved tail; no horse redesign.

75 complete HD poses:25 idle/walk,15 attack,10 casting,15 sleep and10 recoil. Five source views plus three mirrored views give8 directions and7 action sequences. Native idle/walk and attack timing retained, repeated neutral poses alias direction idle. Cast/sleep/recoil are artistic complete-body reconstructions based on the native silhouette, not newly extracted ROM animations. Source-map records every pose and weighted sequence; batch0 uses direction rows, batches1/2 use direction columns. Sleep height80% of standing, anchored to the same baseline. Atlas3840x3072,384px cells,288PPU,80 rectangles including5 unused padding cells. Retail silhouette bounding boxes drive registration.

One enemy sheet plus three anatomical hue masks and four native CLUT LUTs: blue24..31 (brim/wings/boots), gold-orange2..7 and green8..15 (cone/body/tail). Near-neutral highlights are kept. Blue, gold and green regions use brightness shading and native variant ramps. LUTs are shared through the existing HD cache, not generated per frame.

Only lookup18 in `MonsterTurnSpriteView.Reimagined.cs` enables the new art through AssetMode. No original atlas, prefab, collider, AI, movement, status or gameplay changes. Existing Unicorn FlashFade remains4 flash ticks then8 fade ticks at30Hz. The optional authored defeated sequence is available to the generic view but the native FlashFade presenter does not invoke it.

Tools: `prepare_unicorn_hd.py`, `install_unicorn_hd.py`, `check_unicorn_hd.py`. Raw generated sheets, source references, exact prompts,75 individual PNGs, transparent atlas/JSON, all-actions GIF and ZIP are in `ArtExperiments/UnicornHD/FullSheet-v1/`. Generated through built-in imagegen; Python only slices, aligns, resizes, packs and makes masks/LUTs.

Editor evidence is in `Validation/UnicornHD/`:896 weighted selections,56 action-directions,8 LateUpdate facings,4 mode switches,4 palettes and frog/species guards passed. Native12tick FlashFade and6 GPU renders passed.75 alpha/bounds,80 rectangles,200 sequence entries, source hashes and ZIP CRC passed. GPU bounds Classic[83,60,174,169] versus HD[82,60,175,169], within1pixel after width1.034/height1.045 registration and fractional centre adjustment. Compilation and current Console have0errors/warnings. Code index and Graphify updated;6 pre-existing JSON AST failures retained saved records. No gameplay Play mode or persisted settings are used. Visual review during an actual game remains with the owner.


## 2026-11-27 — Univern HD Reimagined
# Univern HD — Redesigned

Species17 (0x11). Native sources `../extracted_assets/rom_monster_sprites/17_Univern.png/.json`:96px cells, origin40/56, bank21725184,643 omitted/shared parts. Classic atlas `Monsters/RetailActions/monster_11.png` retained. Retail action definition in `Tools/build_retail_monster_actions.py`: idle0,walk5,attack15,magic45,sleep10.

100 HD poses:25 idle,25 locomotion,15 attack,10 casting,15 sleep and10 recoil. Five source views plus three mirrored directions. Native idle and locomotion frame order/ticks retained. Attacks reconstruct complete bodies: native windup50/52/54/56/58 at4ticks and follow-through51/53/55/57/59 at2ticks plus authored4tick recovery500..504. Casting, sleep and recoil are artistic reconstructions informed by the native body; they are not newly extracted complete ROM animations. Generated rear-left lunge57 was side-on and replaced with the correctly oriented rear-left recovery503. No body parts are drawn with Python.

The compact wyvern retains a long pointed green face and thin swept horn, blue bat wing arms/feet, gold-orange bands and green segmented curved tail. One enemy-colour atlas with three anatomical hue masks: blue24..31, gold2..7 and green8..15. Four LUTs use native species17 CLUTs. Near-neutral highlights kept. No separate elemental sheets.

Atlas3840x3840,100 rectangles,384px cells,288PPU. Every complete sprite is aligned using native bounding boxes and retail registration. Source map stores native/authored IDs and weighted sequences. Batch0/1 have direction rows; batch2/3 have direction columns. Sleep height80% at the same anchor. Assets live only under `Resources/Reimagined/Monsters/HD/Univern`; lookup17 in `MonsterTurnSpriteView.Reimagined.cs` enables them through AssetMode. No original atlas, prefab, collider, AI or status changes.

Existing AnimateFade plays four authored collapse stages [recoil0,recoil1,sleep0,sleep2] for.5s, then16 native fade ticks. Classic defeat route remains unchanged. Tools `prepare_univern_hd.py`, `install_univern_hd.py`, `check_univern_hd.py`; source references/raw imagegen outputs/prompts/individuals/GIF/atlas/JSON/ZIP in `ArtExperiments/UnivernHD/FullSheet-v1/`. Validation scripts/results are in `Validation/UnivernHD/`. No gameplay Play mode or persisted settings are used; owner visual review in game remains.

Editor checks passed:896 weighted selections,56 action-directions,8 actual LateUpdate facings,4 mode switches,4 palettes, frog/species guards,31 defeat ticks and6 GPU renders.100 alpha/bounds and100 frame rectangles verified. Classic/HD GPU bounds[71,70,187,151]/[71,70,186,151],within1pixel after height1.025 calibration. Native visible alpha bottom100 vs retail pivot112 means.1875world units of hover: validation reads actual opaque pixels, because the HD rectangle includes transparent space down to pivot and its bounds.min.y therefore0 is correct. Compilation passed0errors. Import initially stopped at NoPlay guard while owner was playing; resumed after owner replied, without controlling gameplay/saves. Code index/Graphify updated;6 pre-existing JSON AST failures retain saved records.


## 2026-11-27 — Kid HD integration in progress
# Kid HD — Redesigned

Species4 (0x04), source `../extracted_assets/rom_monster_sprites/04_Kid.png/.json`,96px cells, origin28/43, bank20580352,129 omitted shared parts. Original retail atlas `Monsters/RetailActions/monster_04.png` preserved. Native action definition: idle0,walk5,attack50,sleep10; no native casting action.

75 complete imagegen poses:25idle/walk,15attack,10authoredcasting,15sleep,10authoredrecoil. Five source directions plus3 mirrors give8 facings and7 actions. Native idle/walk and attack/sleep ticks preserved; directional neutral walk poses4/10/16/22 alias the first idle pose, matching silhouette. Attack145..159 uses native2/4/6 timing. Sleep source28..51 is partial: complete crouched bodies are artistic reconstructions, not new complete ROM extractions. Cast and recoil are authored. Rear views curated through direction references. A compact darkpurple baby dragon, orange belly, ivory horns/claws and black winglets retained.

Atlas3840x3072,384px cells,288PPU;80 rectangles including5 unused padding. Source-map records all native aliases. Skin1..6 and belly7..11 native CLUT ramps are separate masks; neutral horns/claws/wings are kept. Four native variant LUTs from one enemy sheet. Only `Resources/Reimagined/Monsters/HD/Kid` and species4 lookup use this art via AssetMode. No original prefab/collider/AI/gameplay changes.

Native Hop defeat remains:14tick parabola and facing drift, HD four-stage clip.5s, then5 fade ticks with Kid-specific sinking. Total20ticks with HD clip; Classic uses its existing animation duration. No presenter changes. Validation in `Validation/KidHD/` checks hop offsets, timing, fade and sprite continuity. No gameplay Play mode or persisted settings. Actual in-game visual review remains with the owner.

Tools `prepare_kid_hd.py`, `install_kid_hd.py`, `check_kid_hd.py`. Raw outputs/reference/prompts/75individualPNGs/GIF/atlasJSON/ZIP in `ArtExperiments/KidHD/FullSheet-v1/`. Built-in imagegen created anatomy; Python only slices/resizes/aligns/packs and creates masks/LUTs.

Validation status:75alpha/bounds and80rectangles offline passed. Editor Import blocked by NoPlay guard; owner asked to exit Play. Compilation CLI interrupted by script reload; no final compile/GPU/runtime results yet. Next: Import,Validate,Render,Defeat,check_kid_hd,Console. Do not mark complete before those checks.


## 2026-11-27 — Dragon HD integration
# Dragon HD — Redesigned

Species3 (0x03). Native `../extracted_assets/rom_monster_sprites/03_Dragon.png/.json`:96px cells,origin35/65,bank20492288,534 omitted/shared parts. Original `Monsters/RetailActions/monster_03.png` preserved. Retail action definition:idle0,walk5,attack50,magic40 (body50),sleep25.

100 complete HD poses:15 native idle,30 native walk,5 unused neutral poses,10 reconstructed attack,15 authored casting,15 authored sleep,10 authored recoil. Native idle8/10/16/10 and complete six-phase walking8/10/8/6/8/10/8/6 with neutral interleaves retained. Attack native100/101,105/106,etc2/6ticks reconstructed into complete bodies because source commands omit shared parts. Casting6/12/18 andsleep14tick breathing are artistic complete-body reconstructions; not newly extracted ROM animations. Five source views plus3 mirrors,8directions/7actions. Generated rear-left attack116 and charge211 faced sideways; curated back-view counterparts121/214 replace them rather than displaying a face toward camera.

Adult silhouette with longneck/smallangularhead,ivory horns,darkpurple scaledskin,orange platedbelly/throat,black foldedbatwings and thicktail retained. Atlas3840x3840/100rectangles/384pxcells/288PPU. One enemy-colour sheet, skin1..6 and belly7..11 masks plus native4LUTs; neutral details kept when outside coloured ramps. Only `Resources/Reimagined/Monsters/HD/Dragon` and species3 lookup in `MonsterTurnSpriteView.Reimagined.cs` enable it via AssetMode. Original prefab/collider/AI/status remain unchanged; native16tick defaultfade retained.

Built-in imagegen created anatomy; Python only slices/aligns/resizes/packs and creates masks/LUTs. Tools `prepare_dragon_hd.py`, `install_dragon_hd.py`, `check_dragon_hd.py`; raws/references/exactprompts/100individuals/GIF/atlasJSON/ZIP in `ArtExperiments/DragonHD/FullSheet-v1/`. Editor evidence `Validation/DragonHD/`. No gameplay Play mode or persisted settings used. Owner visual review in game remains.

Validation so far:100alpha/bounds/rectangles offlinepassed; compile0errors/warnings. Import/runtime/GPU/defeat blocked by NoPlay ownerplaying; pending outsidePlay. No gameplay/saves controlled.


## 2026-11-27 — Killer HD integration in progress
# Killer HD — Redesigned

Species40 (0x28). Native `../extracted_assets/rom_monster_sprites/40_Killer.png/.json`:96px cells,origin47/74,bank23750656,339 omitted shared parts. Classic atlas `Monsters/RetailActions/monster_28.png` preserved. Retail definition idle0/walk5/attack15/magic40(body45)/sleep10.

75 complete HD poses:25idle/walk,15attack,10casting,15sleep,10recoil. Five source views plus3 mirrors give8directions and7actions. Idle1/30 etc alias directionneutral0/2/4/6/8 while preserving native weighted ticks; four native walkphases retained. Attacks31/32 etc retain2/8ticks and authored2tick recovery. Native profileextra2tick duplicate retained as an extra recovery entry. Casting two authored11tick stages, sleep14tick breathing and recoil4tick stages reconstruct complete bodies from partially extracted shared commands. These are artistic reconstructions, not new ROM extractions. Original silhouette: green broadcarapace/helmet,2thin green armsending silvercrescentblades,bluevioletpleatedskirt,brownwaistband/orangegoldbuckle,greenjointedlegs.

One enemy sheet with three nativeCLUT maskregions:green2..6,skirt7..10,buckle18..22;neutral silverblades kept. Four native LUTs. Atlas3840x3072/80rectangles(75poses+5unusedpadding),384pxcells/288PPU. Nativeboundingboxes/retailpivots control registration. Assets only under `Resources/Reimagined/Monsters/HD/Killer`; lookup40 in `MonsterTurnSpriteView.Reimagined.cs` enables through AssetMode. Classic/prefab/collider/AI/status/default16tickfade retained.

Tools `prepare_killer_hd.py`, `install_killer_hd.py`, `check_killer_hd.py`; originalreferences/raws/exactprompts/75individualPNGs/GIF/atlasJSON/ZIP in `ArtExperiments/KillerHD/FullSheet-v1/`. Built-in imagegen created anatomy; Python only slices/aligns/resizes/packs and makes masks/LUTs. Editor evidence `Validation/KillerHD/`. No gameplay Play mode or persisted settings. Owner visual review in game remains.

Validation:75alpha/bounds/80rectangles/ZIPCRC/sourcehashes offlinepassed; compile0errors/warnings. Import/Validate/Render abortedNoPlay guard whileownerplaying. Editor GPU/runtime/fade andfinaltextureimport stillpending. Next outsidePlay runValidation/KillerHD scripts andcheck_killer_hd.py. No gameplay/saves controlled.


## 2026-11-27 — Tyrant HD integration in progress
# Tyrant HD — Redesigned

Species43 (0x2B). Native `../extracted_assets/rom_monster_sprites/43_Tyrant.png/.json`:96px cells,origin33/51,bank24014848,814 omitted shared parts. Classic retail `Monsters/RetailActions/monster_2b.png` preserved. Retail actions idle0/walk5/attack15/magic45(body20)/sleep25.

75 complete HD poses:25idle/walk,15attack,10casting,15sleep,10recoil. Five source views plus3mirrors give8directions/7actions. Native idle0/1/2 etc alias neutral0/3/6/9/12 with weighted ticks8/10/12/8 retained; allfour walkphases and8entrywalktiming retained. Attack36/37/38 etc native2/2/6/2 ticks retained. Casting two22tickstages, sleep14tickbreathing and recoil4tickstages are authored completebody reconstructions, not newly extracted ROM animations. Generated frontal recoil701 facedbackwards and uses correct frontalneutral0. Original squat redquadruped/hugegoldhorns/olivesegmentedscorpiontail retained.

One enemy sheet,3 masks and4 nativeCLUT LUTs: redbody10..14,goldhorn2..5,olivefeet/tail6..9. Atlas3840x3072,384pxcells,288PPU,80rectangles(75poses+5unusedpadding). Nativeboundingboxes and retailpivots drive registration. Art only under `Resources/Reimagined/Monsters/HD/Tyrant`; species43 lookup in `MonsterTurnSpriteView.Reimagined.cs` enables via AssetMode. Original prefab/collider/AI/status/default16tickfade unchanged.

Built-in imagegen created anatomy; Python slices/aligns/resizes/packs and produces masks/LUTs. Tools `prepare_tyrant_hd.py`, `install_tyrant_hd.py`, `check_tyrant_hd.py`; reference/raw/exactprompts/75individuals/GIF/atlasJSON/ZIP in `ArtExperiments/TyrantHD/FullSheet-v1/`. Editor evidence `Validation/TyrantHD/`. No gameplay Play mode or persisted settings used. Owner visual review in game remains.

Validation:75alpha/bounds/80rectangles/ZIPCRC/sourcehashes offlinepassed;compile0errors/warnings. Import blockedNoPlay ownerplaying;finaltextureimport/runtime/GPU/fade remainpending. NextoutsidePlay runValidation/TyrantHD scripts andcheck_tyrant_hd.py. No gameplay/saves controlled.


## 2026-11-27 — Barong HD integration in progress
# Barong HD — Redesigned

Species31 (0x1F). Native `../extracted_assets/rom_monster_sprites/31_Barong.png/.json`:96px cells,origin36/52,bank22958080,316 omitted shared parts. Classic `Monsters/RetailActions/monster_1f.png` preserved. Retaildefinition idle0/walk5/attack15/magic40/sleep20. Native idle4poses and walk4phases retained with full weighted sequences. Attack2/2/6/2 native timing retained in three regenerated complete bodies. Source-map records every pose/timing.

100 atlas poses:25idle(includes5unusedneutrals),25walk(includes5unusedneutrals),15attack,10authoredcasting,15authoredsleep,10authoredrecoil.5nativeviews+3mirrors,8directions/7actions. Sleep/casting/recoil are artistic reconstructions based on original body, not newly extracted ROM animations. Generated sleep rows2/3 reopened eyes; replaced with the matching first closed-eye row. Strong recoil added extra forelimbs and uses matching first recoil pose. Those curated repeats are explicit;100atlasposes are not100unique drawings.

Goldornatelionmask/greeneyes/redmuzzlecrestpaws/purplelayeredmane/darkhiddenbody retained. Maskregions:purple11..15,gold2..6,red7..10; greeneyes andivoryfangs kept. Deep torso shadows belowbrightness55 retained to avoid lifted red blocks.4nativeLUTs fromoneenemy sheet. Atlas3840x3840/100rectangles/384pxcells/288PPU. Originalboundingboxes/retailpivots drive registration. Only `Resources/Reimagined/Monsters/HD/Barong` and species31 lookup in `MonsterTurnSpriteView.Reimagined.cs` enable viaAssetMode. Classic/prefab/collider/AI/itemexchange/status/default16tickfade unchanged.

Built-in imagegen creates anatomy; Python slices/aligns/resizes/packs and makes masks/LUTs. Tools `prepare_barong_hd.py`, `install_barong_hd.py`, `check_barong_hd.py`; references/raws/exactprompts/100individuals/GIF/atlasJSON/ZIP in `ArtExperiments/BarongHD/FullSheet-v1/`. Editor evidence `Validation/BarongHD/`. No gameplayPlay or persistedsettings used; owner visual review in game remains.

Validation:100alpha/bounds/rectangles/ZIPCRC/sourcehashes offlinepassed;compile0errors/warnings. Import abortedNoPlay ownerplaying; finaltextureimport/runtime/GPU/fade remainpending. NextoutsidePlay runValidation/BarongHD scripts andcheck_barong_hd.py. No gameplay/saves controlled.



## 2026-11-27 — Battnel HD Reimagined (Codex)
Imagegen100bodyposes,5sourceviews+3mirrors,7states; installed only Resources/Reimagined/Monsters/HD/Battnel and lookup13. Native species13 bank0x1462000;idle6phase/staticwalk/attack40/magic45 timing retained. Fragmented command bodies reconstructed; hit/collapse/sleep authored, rear sleep curated closed-eye; not claimed original art. CLUT blue2..7/orange8..11/magenta12..14 mask and4LUTs. Classic/prefab/collider/AI preserved. Editor import/896weighted/56actions/8facings/4modes/4palettes/frog/16defeat ticks/6GPU passed without Play. Anchor identical; GPU bounds within1px; compile/currentConsole0errors. Art/prompts/GIF/ZIP ArtExperiments/BattnelHD/FullSheet-v1;Tools/install_battnel_hd.py/check_battnel_hd.py;Validation/BattnelHD;Documentation/BattnelRedesignedSprites.md. Owner visual review in-game remains.


## 2026-11-27 — Nyuel HD com e sem joquei (Codex)
Duas folhas imagegen75poses/80rectangles cada,7states8facings,3maskregions/4nativeLUTs. Native14 bank0x1477000; mounted0..4/bare5..9 and pairedwalking referenced. MonsterTurnSpriteView.Reimagined lookup14 selects NyuelMounted unless native NyuelIndexed racing atlas, then Nyuel bare, preserving separate Koh/jockey in races. Default Classic and original assets/gameplay/colliders/AI/fade untouched. Walk/attack/cast timings retained; complete sleep/recoil/collapse authored. Idle directional cels curated instead of mixing views as phases. User requested visible eyes then refined to black strokes only: final6raw *-lines.png, no white eyes installed. Rider fixed palette mask is coarse approximation, documented. Editor both896weighted/56actions/8facings/4modes/4palettes/frogguards,4form switches,32defeat ticks,12GPU passed without Play;nativeanchor0.09375both,Classic/HDwithin1px. Compile/currentConsole0errors.150alpha/bounds,160rectangles,384entries,originalSHA/bothZIPCRC passed. Tools/install_nyuel_hd.py/check_nyuel_hd.py;ArtExperiments/NyuelHD/FullSheet-v1;Validation/NyuelHD;Documentation/NyuelRedesignedSprites.md. Owner visual review in-game remains.


## 2026-11-27 — Dreamin HD Reimagined (Codex)
75imagegenposes/80rectangles,5views+3mirrors,7states,enemyorangegoldCLUT8..13mask/4nativeLUTs. Source species26 bank0x1579800. Native3phaseidle/4entrywalk timing retained;attack25/magic30 durations mapped to reconstructed completebodyposes; authoredsleep/recoil/collapse documented. Nativefireorb command graphics not baked into HDbody. Lookup26 added to MonsterTurnSpriteView.Reimagined only;Classic/prefab/AI/sleepabilities/collider/SFX/fade unchanged. Editor896weighted/56actions/8facings/4modes/4palettes/frog/16fade/6GPU passed,noPlay. Nativeanchor0.109375 identical,Classicwithin1px;compile/currentConsole0errors0warnings;75alpha/bounds/272entries/originalSHA/ZIPCRC passed. Art ArtExperiments/DreaminHD/FullSheet-v1,Tools/install_dreamin_hd.py/check_dreamin_hd.py,Validation/DreaminHD,Documentation/DreaminRedesignedSprites.md. Ownerreviewingame.


## 2026-11-29 — Takopoo HD Reimagined (Codex, needs Editor test)
9imagegenposes aligned to native arcade frames (TOWN.BIN idle0x800F7968/reaction0x800F79E8). Installed1536x1536/512cells/192PPU onlyResources/Reimagined/Town/Minigames/TakopooOriginal. Nativeclips60ticktiming/scale/origins retained;originalSHA unchanged. ArcadeOriginalSpriteView optionalPPU24fallback, modeChanged/re-enable reload preserves ink/reaction/time, reusesrenderer and releasesoldsprites. Soilclawfallback maintained by design butruntime test pending. Texture-only import passed1536x1536;compile0errors;9alpha/bounds/nativeclip/ZIPCRC/hash checks passed. Validate.cs abortedNoPlay twice while ownerplays; no gameplay/saves driven. OutsidePlay runValidation/TakopooHD/Validate.cs, inspectGPU/Console,check_takopoo_hd.py,update docs/complete. Tools/install_takopoo_hd.py/check_takopoo_hd.py;ArtExperiments/TakopooHD;Documentation/TakopooRedesignedSprites.md. FrogHD separately paused with exactnextstepinHANDOFF.


## 2026-11-29 — Tres folhas Troll HD corrigidas (Codex)
User attachments exec-6daed875/15052474/f5f30886 regenerated with builtin imagegen. Sword action sheet duplicatehands corrected; bow action/walk sheets replaced with recognizable compact crossbows. Three5x5transparent sheets/75cells verified with existing splitter, visual anatomy/prop review;ZIPCRC passed. Saved ArtExperiments/TrollHD/Corrections-v2 with PROMPTS/README/validation/ZIP. Delivery is replacement art for the attached3sheets;runtime atlases not repacked or changed. Unitycompile up-to-date0errors.


## 2026-11-29 — Kewne HD: escala menor e alinhamento das folhas

Tools/normalize_kewne_hd.py aplica redução uniforme por referência de cabeça nas menores poses de locomoção de cada vista, sem ampliar quadros. Registra cabeça x256 e pés y440 em 100 poses; reexporta 7 ações, 8 direções e 272 células. Quatro poses traseiras incorretamente frontais/laterais foram trocadas por fases traseiras existentes. Arte em ArtExperiments/KewneSpriteHD/FullSheet-v2-aligned, com PNGs, GIFs, JSON, contato e ZIP. Fontes preservadas por SHA256; 100 limites/contatos/escalas, ZIP CRC, compilação e Console atual sem erros passaram. Prévia visual conferida; limitações de desenho/direção das ações especiais anteriores permanecem. Runtime não substituído nesta entrega de folhas. CODE_INDEX regenerado.


## 2026-11-29 — Ashra HD integrado apenas no Redesigned

Geradas75poses por imagegen a partir de11_Ashra extraido, banco0x1437000/celulas128/origem33,99. Instalados atlas3840x3072/80rectangles/288PPU, JSON7acoes8direcoes e mascaraRGB/4LUTs nativas; lookup11 em MonsterTurnSpriteView.Reimagined.cs. Fonte omite964partes compartilhadas; acoes especiais e vistasHD sao reconstrucoes artisticas, nao nova extracao. Idle/walk preservam8comandos e pesos nativos; gameplay continua dono das duracoes. Classic/prefab/AI/colliders/status e fade nativo16ticks preservados.

Tools/install_ashra_hd.py e check_ashra_hd.py; Documentation/AshraRedesignedSprites.md; ArtExperiments/AshraHD/FullSheet-v1 comfontes/prompts/75PNGs/GIF/ZIP/JSON. Paletas separadas red/ivory1..5,gold6..9,violet10..12. Importacao de assets passou3840x3072/12mips/uncompressed/naolegivel. Consulta inicial Editor teve timeout30s; status ready/compilacao confirmados; import e demais evals depois completaram. Usuario liberouEditor: Validate896weighted/56acoes-direcoes/8LateUpdate/4modos/4paletas/guards/anchor passou; Render6GPU/Classic-HD dentro1px/damageflash; Defeat16ticksfade passou. Offline75alpha/80rects/256sequenceentries/ticks/hashoriginais/ZIPCRC passou; compile eConsoleatuais0erros0warnings. SemPlay/save. Indice regenerado. Revisao visual final da partida pelo usuario.


## 2026-11-29 — Killer HD: importacao e validacao concluidas

O atlas e lookup40 ja estavam instalados; faltava concluir importacao/testes antes bloqueados pelo Play. Executados Validation/KillerHD/Import.cs,Validate.cs,Render.cs,Defeat.cs foraPlay:3840x3072/12mips,896weighted/56acoes-direcoes/8LateUpdate/4modos/4paletas/guards/grounded e6GPU passaram. BoundsClassic[76,58,182,191],HD[76,58,181,191],diferenca<=1px. Fadeoriginal16ticks preservouHD. Tools/check_killer_hd.py passou75poses/80rects/194entradas/ZIPCRC;compile/Consoleatual0erros0warnings. Nenhum novo desenho ou alteracao de gameplay/prefab foi necessario; Classic preservado. HANDOFF pendenciaKiller removida.


## 2026-11-29 — Troll sword: three hand/prop corrections

User identified r2c3/r3c3 with forward hand disconnected from sword behind head and r5c2 holding sword on wrong side. Built-in imagegen edit saved separately as ArtExperiments/TrollHD/Corrections-v3/TrollSword-actions-HD-v3.png with README,prompt,validation. Two forward hands now grip blade handle, old rear weapon removed; rear r5c2 sword is anatomicalRIGHT/viewerRIGHT.25alpha/nonclipping cells passed and grips visually reviewed; original image preserved. Other art may be resampled by imagegen. No runtime integration requested/performed. Compile/currentConsole0errors.


## 2026-11-29 — Beldo HD somente Redesigned

BancoautenticadoDUNGEON0x904800/CLUT+0x2F000 exportado648poses/159anim/96px/origem47,57 em ArtExperiments/BeldoHD/FullSheet-v1/56_Beldo. Referencias do corpo e retratoAccepted guiam75cels imagegen;7states8directions/3840x3072/80rects/288PPU. Arte e acoes sao reconstrucoesHD;pesos de96..100/104..108/112..116 preservados,no novoefeito extraido. Species56RGB naotemCLUTcatalog:semLUT/mask/elementrecolorinventado.

Lookup56 noMonsterTurnSpriteView.Reimagined;novo InitializeReimaginedPresentation carregaoverlaysemreconstruirClassic cedo. SpawnActor56chamaexplicitamente (includeInactive) poisMonsterPalettes.Apply retornaantes porausenciadeCLUT. Primeira chamadaSetPalette noprefabinativo falhouBuildFrames comcolunas0;testeactualSpawncapturou;APIoverlaycorrigiu e4checksrepetidospassaram. Ambosboss40F/vision31F usamroute,prefabClassicinalterado;dialogos/rescuestrikeremoval/AI/colliders/fade16ticks preservados.

Validation/BeldoHD Import3840x3072/12mips,Validate896weighted/56acoes/8LateUpdate/4modos/4paletteenum RGBidentico/guards/anchor,Render6GPU/Classic-HD<=1px/flash,Defeat16ticks,Prefab6checks eSpawn4checks passaram foraPlay. Controllerhost nuncaativado,semStartsave/PlayerPrefs. Offlinecheck75alpha/80rects/312entries/nativeweights/hashes/ZIPCRC passou. Compile/Console0errors,1preexistingUAC0005 PipelineDisconnectedResponseTests108. Tools/install_beldo_hd.py/check_beldo_hd.py,Documentation/BeldoRedesignedSprites.md,PROMPTS/README/GIF/ZIP. Indice atualizado;grafo atualizado incrementalcode-only (29583nodes/86957edges),com.graphifyignoreexcluindoLibrary/Temp/Obj/Builds/Logs.


## 2026-11-29 — Golem HD somente Redesigned

Geradas75celsimagegen guiadaspor44_Golem nativo,banco0x16fc800/96px/origem33,68/229partescompartilhadasomitidas. Atlas3840x3072/80rects/288PPU/7states8directions;lookup44apenasHD. Nativeweights idle0/walk5/attack15/magic50/sleep10retidos;poses completas/entreposes sao reconstrucaoartistica. FonteClassic/prefab/colliders/AI/combate e16tickfade preservados. C# atual usaataque/castgenericos;selectorpunchestendidodecompnaofoinovoescopo.

Maskbronzeindices1..6+12combinados (12midtoneaproximadopelo materialHD),4LUTsnativas;blackjoints remainneutral. LUTendepsblack/whiteoutsideoriginalrangeevitamflatshadows/highlights,mantendoknotsoriginais. Tools/install_golem_hd.py/check_golem_hd.py,Documentation/GolemRedesignedSprites.md,ArtExperiments/GolemHD/FullSheet-v1raws/75frames/GIF/ZIP/prompts/JSON. Import3840x3072/12mips eEditor896weighted/56actions/8LateUpdate/4mode/4palettes/guards/anchor/6GPU/16fade passaram,Classic-HD<=1px. Offline75alpha/80rects/400entries/nativeweights/hashsource/ZIPCRCpassed;compile/currentConsole0errors0warnings. SemPlay/saves;indiceatualizado. Usuarioavaliarvisualnapartida.


## 2026-11-29 — Hikewne HD somente Redesigned

75celsimagegen guiadospor01_Hikewne nativo/banco0x1360000/96px/origem43,60/754sharedpartsomitidos. Atlas3840x3072/80rects/288PPU/7states8directions;lookup1 nooverlayHD. Nativeidle4/2/6/8 ewalk2/4/6/8 e sleep4weightsretidos;attack/magicoriginaiscontêm1pose/2ticks,continuidadeHDautoralexplicitamente. Quatro64entryCLUTsnativasidenticasassertadas,coresRGBfixas semmask/LUTinventados. Classic/prefab/AI/combat/status/collider/16tickfadeinalterados.

Tools/install_hikewne_hd.py/check_hikewne_hd.py,Documentation/HikewneRedesignedSprites.md,ArtExperiments/HikewneHD/FullSheet-v1 fontes/75PNGs/GIF/ZIP/prompts/JSON. Import3840x3072/12mips eEditor896weighted/56actions/8LateUpdate/4modes/4identicalpalettes/guards/anchor/6GPU/16fade passaram. Width2%calibrationClassic-HD<=1px. Offline75alpha/80rects/184entries/sourceSHA/ZIPCRCpassed;compile/currentConsole0errors0warnings. SemPlay/saves. Indice atualizado;usuarioavaliarvisualnapartida.


## 2026-11-29 — Ifrit HD Redesigned

75posesimagegen referenced05_Ifrit/bank0x13b6000/96px/origin48,59;packed3840x3072/80rects/288PPU/7states8directions. Lookup5onlyHD;Classic/prefab/AI/combat/collider/SFX/fade16ticks unchanged. Nativeidle/walk/sleep/magicweights retained;partialattack continuityHDauthored. RGBmaskred10..15/gold8,9,10,4 materialapproximation,4nativeLUTs/black-whiteendextension;neutralblack/silver/white preserved. Transparentalpha verifiedcomposite;toolinlinebrownwasRGBintransparentpixels. Extraalternativegenerationdiscarded. Tools/install_ifrit_hd.py/check_ifrit_hd.py;Documentation/IfritRedesignedSprites.md;artprompts/raws/75PNGs/GIF/ZIP/metadata. EditorImport3840x3072/12mips,896weighted/56actions/8LateUpdate/4modes/4palettes/guards/anchor/6GPU/16fadepassed,Classicwithin1px. Offline75alpha/80rects/259entries/nativeweights/hash/ZIPCRCpassed;compile/currentConsole0errors0warnings. NoPlay/saves. Indexregenerated.


## 2026-11-30 — Kraken HD somente Redesigned (Codex)

Generated75HD poses with imagegen using native species33/bank0x1610000,96px cells/origin30,54. Installed80rects/7actions/8directions via existing AssetMode HD lookup33. Tools/install_kraken_hd.py and check_kraken_hd.py; ArtExperiments/KrakenHD/FullSheet-v1; Documentation/KrakenRedesignedSprites.md. Native idle/attack/magic/sleep weights preserved, native walk stages subdivided without changing total duration. Special poses reconstructed rather than extracted; shared VRAM effects not reinvented. Three native palette families2..7/8..11/12..15; cyan jewel uses blue family as documented approximation. No Classic/AI/collision/gameplay changes.

Editor Validation/KrakenHD import/896weighted/56actions/8facings/4modes/4palettes/6GPU/20Hop ticks passed without Play or saves. Bounds Classic<=1px; native hop drift/no sinking retained. Offline75alpha/80rects/224entries/timings/hashes/ZIPCRC passed. Compile/currentConsole0errors0warnings. Owner visual review in game remains; no implementation pending.


## 2026-11-30 — Maximum HD somente Redesigned (Codex)

Generated75poses with imagegen from extracted species45/bank0x1712000,112px cells/origin45,81. Installed80rectangles/7actions/8directions via existing AssetMode lookup45. Tools/install_maximum_hd.py, check_maximum_hd.py; ArtExperiments/MaximumHD/FullSheet-v1; Documentation/MaximumRedesignedSprites.md; Validation/MaximumHD. Idle0/walk5/attack15/sleep10 native weights retained; shared magic45 effect has reconstructed HD body20 casting cycle. Explicit claw strike/follow-through/casting/sleep/recoil, head-size and horizontal registration; no claimed HD extraction. Three native ramps1..6/8..11/12..15; tiny green eye fourth family remains fixed approximation. Classic/AI/collision/combat/default16tickfade unchanged.

Editor import/896weighted/56actions/8facings/4modes/4palettes/6GPU/16fade passed without Play or saves. Bounds Classic<=1px and native anchor; offline75alpha/80rectangles/256entries/native timing/hashes/ZIPCRC passed. Compile/current Console0errors0warnings. Owner visual review in game remains; implementation complete.


## 2026-11-30 — Nyuel da torre sem joquei (Codex)

MonsterTurnSpriteView.Reimagined.cs default species14 now selects Nyuel (bare); removed atlas-name conditional choosing NyuelMounted for tower source. Existing mounted artwork retained; race still renders its independent riders. Classic assets unchanged. Updated Validation/NyuelHD/Forms.cs,Validate.cs,Defeat.cs and Documentation/NyuelRedesignedSprites.md. Editor4source/mode form checks,896weighted/56action-directions/8facings/4modes/4palettes/native anchor/16fade passed outside Play. Compile0errors0warnings/current Console0errors. No save writes.


## 2026-11-30 — Golem HD reconfirmado (Codex)

Repeated request already implemented. Confirmed species44 HD lookup and existing75poses/8directions/4palettes. Re-ran offline75alpha/80rects/400entries/nativeweights/hashes/ZIPCRC and Editor896weighted/56actions/8facings/4modes/4palettes/nativeanchor guards successfully. Existing artwork retained; no regeneration or gameplay change.


## 2026-11-30 — Naplass HD somente Redesigned (Codex)

Generated75imagegen poses from native species37/bank0x1666000/112px cells/origin45,76. Installed80rectangles/7actions/8directions and lookup37. Three palette families gold2..5/ochre6,7,8,9,12/pink10,11,13;4native LUTs with HD value endpoints. Native idle0/walk5/attack15/magic30/sleep25 command weights retained; HD body/in-betweens/neck-strike/sleep/recoil authored rather than extracted. Per-row walk/cast crest registration prevents folded neck from shrinking body;1.5%height calibration matches Classic. Narcolepsy/status/gameplay/collision/Classic/default16fade unchanged.

Tools/install_naplass_hd.py/check_naplass_hd.py, Documentation/NaplassRedesignedSprites.md, ArtExperiments/NaplassHD/FullSheet-v1, Validation/NaplassHD. Import passed while owner Play; guarded object checks waited until user exited. Then896weighted/56actions/8facings/4modes/4palettes/6GPU/16fade passed without Play/save writes,Classic<=1px. Offline75alpha/80rectangles/200entries/nativeweights/sourcehash/ZIPCRC passed. Compile0errors0warnings/currentConsole0errors,3existing warnings. Owner visual review in game remains.


## 2026-11-30 — Tyrant HD integration completed (Codex)

Existing species43 HD75poses/80rects/7states8directions/4palettes imported and validated. Import3840x3072/12mips,896weighted/56actions/8facings/4modes/4palettes/nativeanchor/6GPU/16fade passed,Classic<=1px. Offline75alpha/200entries/ZIPCRC passed. Updated Validation/TyrantHD/Validate.cs and Render.cs, new PaletteCache.cs. MonsterPalettes.Recolor now rejects destroyed cached Unity textures and replaces stale entries through indexer; explicit destroy/rebuild/reuse test passed. No artwork regeneration or gameplay changes. Documentation/TyrantRedesignedSprites.md and HANDOFF pending item closed; no Play/save writes. Compilation0errors0warnings. Owner visual review in game remains.


## 2026-11-30 — Saber HD somente Redesigned (Codex)

Generated75imagegen poses using native species9/bank0x140c000,96px cells/origin34,55. Installed80rects/7actions/8directions via lookup9. Indigo2..6/teal7..13 masks and4nativeLUTs; black/ivory/orange details fixed. Native idle0/walk5/attack15/magic45/sleep25 command weights retained, complete HD motion/specials reconstructed. Largest connected teal region registers head/shoulder scale excluding raised wrists;2.5%height calibration matches Classic within1px. Gameplay/wall-break ability/prefab/collision/AI/default16fade and Classic preserved.

Tools/install_saber_hd.py/check_saber_hd.py, Documentation/SaberRedesignedSprites.md, ArtExperiments/SaberHD/FullSheet-v1, Validation/SaberHD. Import3840x3072/12mips/896weighted/56actions/8facings/4modes/4palettes/nativeanchor/6GPU/16fade passed outsidePlay. Offline75alpha/80rects/216entries/nativeweights/sourcehash/ZIPCRC passed. Compilation0errors0warnings. Owner visual review in game remains. No Play/save writes.


## 2026-11-30 — Snowman HD somente Redesigned (Codex)

Generated75imagegen poses from native species10/bank0x1421800,96px cells/origin36,41. Installed80rects/7states/8directions,lookup10. Native spherical teal horned body, indigo arms, tiny feet, pale patches reconstructed; no conventional white snowman additions. Indigo2..6/teal7..14 masks/4nativeLUTs, pale details fixed where neutral. Native single-frame idle0 retained; walk5/attack15/magic45/sleep25 weights retained; shared-effects/body40 references and complete HD specials authored. Classic/prefab/AI/wall-break/status/collision/combat/default16fade preserved.

Tools/install_snowman_hd.py/check_snowman_hd.py; Documentation/SnowmanRedesignedSprites.md; ArtExperiments/SnowmanHD/FullSheet-v1; Validation/SnowmanHD. Import3840x3072/12mips/896weighted/56actions/8facings/4modes/4palettes/nativeanchor/6GPU/16fade passed outside Play. Classic<=1px. Offline75alpha/80rects/200entries/nativeweights/sourcehash/ZIPCRC passed. Compile/currentConsole0errors0warnings. No Play/save writes. Owner visual review in game remains.

## Stealth HD Redesigned (2026-11-30)
Arte imagegen75poses/80rects,lookup35 somenteReimagined. Banco0x163b000,2rampas4LUTs, pesos nativos e cegueira/AI preservados. EspeciaisHD reconstruídos. Editor896weighted/56actions/8facings/4modes/4palettes/6GPU/16fade passaram,Classic<=1px. Offline75alpha/160entries/hash/ZIPCRC passou. Documentation/StealthRedesignedSprites.md,Validation/StealthHD. SemPlay;revisão visual em partida pelo usuário.

## Weadog HD Redesigned (2026-11-30)
Imagegen75poses/80retângulos/7estados8direções,atlas3840x3072/288PPU,lookup34 somenteReimagined. Banco0x1625800/96px/origem45,68;direções nativas traseira→frente remapeadas4-d. Pesos positivos idle0/walk5/attack15/magic40/sleep10 preservados;comandos0ticks não viram intervalos. EspeciaisHD reconstruídos,não extraídos. Uma máscara mauve e4LUTs nativas;índices1,2,4,5,6,8,10..15,19..21,23;cyan18 excluído. MáscaraRGB aproximação artística. Cabeça normalizada pela faixa superior30%sem braços;largura+1,5%calibradaGPU. Ataque físico+drenoMP/IA/colisores/Classic/fade16inalterados. Editorimport/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram;Classic<=1px. Offline75alpha/80rects/256entries/hashes/ZIPCRC passaram. Compile eConsole atuais0errors0warnings;semPlay/saves. Tools/install_weadog_hd.py/check_weadog_hd.py,Validation/WeadogHD,ArtExperiments/WeadogHD/FullSheet-v1,Documentation/WeadogRedesignedSprites.md. Revisão visual em partida pelo usuário.

## Volcano HD Redesigned (2026-11-30)
Imagegen75poses/80retângulos/7estados8direções,atlas3840x3072/288PPU,lookup28 somenteReimagined. Banco0x15a4800/96px/origem37,53;idle0/sleep25estáticos,walk5/attack30/magic50pesos preservados. EspeciaisHD reconstruídos,magic_body15nativo composto. Duas máscaras casco1..6/azul12..15 e4LUTs nativas;segmentaçãoRGB artística. Componente laranja lateral isola casco do bico;altura+2%calibradaGPU. Classic/AI/obstáculos/colisores/combate/SFX/fade16inalterados. Import/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px/âncora idêntica. Offline75alpha/80rects/272entries/hash/ZIPCRC passaram;compile/currentConsole0errors0warnings. SemPlay/saves. Tools/install_volcano_hd.py/check_volcano_hd.py,Validation/VolcanoHD,ArtExperiments/VolcanoHD/FullSheet-v1,Documentation/VolcanoRedesignedSprites.md. Usuário revisar na partida.

## U-Boat HD Redesigned (2026-11-30)
Imagegen75poses/80retângulos/7estados8direções,atlas3840x3072/288PPU,lookup24 somenteReimagined. Banco0x154e800/96px/origem48,62;idle0/walk0/attack35/magic65/sleep70pesos preservados. EspeciaisHD reconstruídos,não extraídos. Duas máscaras mandíbula2..7/casco8..15 e4LUTs nativas;segmentaçãoRGB artística. Medição por erosão21px só na máscara de cálculo exclui partes estreitas,não modifica arte;diâmetro ecentro do casco normalizados. Classic/IA/SelfiChase/combate/colisores/SFX/fade16inalterados. Editorimport/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px. Offline75alpha/80rects/400entries/hash/ZIPCRC passaram;compile/currentConsole0errors0warnings. Validador usaKewne2como espécie semHDgenérico (view dedicado),pois24agora temHD. SemPlay/saves. Tools/install_uboat_hd.py/check_uboat_hd.py,Validation/UBoatHD,ArtExperiments/UBoatHD/FullSheet-v1,Documentation/UBoatRedesignedSprites.md. Revisão em partida pelo usuário.

## Nico HD Redesigned (2026-11-30)
Arteimagegen48poses daNico da cidade baseada noRetail/niko.png/json e detalhes do retratoHD. FonteF_act_niko slot11,TOWN.BINinitializer0x4c07c,tabelas0x800d6568/6570,packages6/1. OverlayResources/Reimagined/Town/Residents/Retail/niko3072x2304/384cells/160PPU,pivotoriginal/grounding24. Mesmos48IDs,12clips4direções e100%ticks/loops;especiaisHDreconstruídos. Hairgreenregistration/crouchmarginfit ealphacleanup32/255;imagegenremoveufundocinza inicial. RetailTownResidentSpriteView agora partial,PPUscaleopcional(default1),cleanupEditorseguro;novo partial.Reimagined escutaAssetMode sóniko,preserva clip/ticks/facing/moving/seated/material/MPB ereutilizarenderer. RetailResidentBanks preservaTrilinearsóHDniko. SemnovasalocaçõesUpdate/LateUpdate. Nicojovem/piscina/retratos/quests/IA/colisorespreservados. Editorimport3072x2304/12mips/384weighted/12clips/4directions/4modes+state+sameRenderer/2legacyguards(NicoDad,pool)/ApplyBankreal+idempotent+oldmodularremoved/8GPU≤2px passaram;offline48alpha/nativeclipsticks/hashes/ZIPCRC passaram. Compile/currentConsole0errors0warnings. InitialimportCLIexcedeutimeout,Editorready/reexecuçãoconfirmou. Graphifyatualizado. Tools/install_nico_hd.py/check_nico_hd.py,Validation/NicoHD,ArtExperiments/NicoHD/FullSheet-v1,Documentation/NicoRedesignedSprites.md. SemPlay/saves;usuáriorevisarvisualempartida.

## Selfi HD Redesigned (2026-11-30)
Selfi cidade/torre usa selfy_equipped;overlayReimagined3072x2304/384cells/106.6667PPU,scale4de96,pivotnativo/ground16. FonteDUNGEONresource50/bank0x177d800,idle33/walk18,Tools/build_selfi_equipped.py. Imagegen36posesúnicas em48IDs originais (lado repetido),2clips4direções/ticks30Hz preservados. Chapéupúrpura/faixadourada/cabelosazuis/cajado comcrescente1orbe;roupadetalhada portraitAccepted. Esferaextra foi removida doidle e8poseslaterais separadas geradas para caminhadacorrigida. Pythonalpha32/slicing/hatregistration/pivots/packing;artenova,nãoextraídaHD. PartialRetailTownResidentSpriteView.Reimagined generalizada para nomesexatosniko/selfy_equipped;PPUoptionaljáexistente,reloadpreservaestado/material/MPB/facing/samerenderer;RetailResidentBankspreservaTrilinearHDdessasduas. Piscina/civilSelfi/retratos/diálogos/quest/IA/música/colisorespreservados. Import/64weighted/4modos/3legacyguards/ApplyBankreal+idempotência/8GPU<=1px passaram;Nico regressão384weighted/4modos/2guards passou. Offline48alpha/atlas/clips/ticks/hashes/ZIPCRC passou;compile/currentConsole0errors0warnings. Graphifyatualizado. SemPlay/saves;usuáriorevisaremjogo. Tools/install_selfi_hd.py/check_selfi_hd.py,Validation/SelfiHD,ArtExperiments/SelfiHD/FullSheet-v1,Documentation/SelfiRedesignedSprites.md.

## Patty HD Redesigned (2026-11-30)
Arteimagegen36posesdaPatty para banco paty,fonteF_act_paty slot8,TOWN.BINinitializer0x4d95c,tabelas0x800d6988/6990,packages6/1. OverlayResources/Reimagined/Town/Residents/Retail/paty3456x2160/432cells/160PPU,conteúdo384nominalscale6com24pxmargens,pivô recalculadopela margem/ground30 mantendoâncoranativa. Paddingnecessárioparapontafina de cabelo quechegavaàbordaceloriginal;altura frontal+1%GPU. Mesmos36IDs/12clips4direções/ticks60Hz/loops;gestosreconstruídos guiadospelasposes,roupa/cabelodetalhesportraitAccepted. Pythonalpha32/slicing/pinkhairregistration/nativebounce/paddingpacking;imagegendesenha. HasHdResidentArt adicionaexatopaty,reusainfraNico/Selfi/reloadpreservandoestado/renderer. Semalterarserviço/pratosprocedurais/quests/IA/diálogos/música/colisores/retratos/piscina. Editorimport/384weighted/4modos/2guards/ApplyBankreal+idempotência/8GPU<=1px/servirwalk→idleHD passaram;Nico384weighted eSelfi64weightedregressõespassaram. Offline36alpha/atlas/clips/ticks/hashes/ZIPCRC;compile/currentConsole0errors0warnings. Graphifyatualizado. Tools/install_patty_hd.py/check_patty_hd.py,Validation/PattyHD,ArtExperiments/PattyHD/FullSheet-v1,Documentation/PattyRedesignedSprites.md. SemPlay/saves;usuário conferirvisualnapartida.

## 2026-11-30 — Vivian, Fur, Cherrl, Mia e Ghosh HD

- Imagegen criou 186 poses HD baseadas nos bancos retail nativos: Vivian36, Fur30, Cherrl39, Mia36, Ghosh45. Arte autoral interpretada a partir dos sprites, não extração HD. As folhas completas, fontes, hashes, alinhamento, PNGs individuais, GIFs e ZIPs ficam em ArtExperiments/<Nome>HD/FullSheet-v1.
- PNG/JSON em Resources/Reimagined/Town/Residents/Retail, allowlist RetailTownResidentSpriteView.Reimagined ampliada. Classic intacto; mesmos IDs/12clips por banco/ticks/loops e âncora de chão. Células432 com margem24 e PPU160. Ghosh mantém8direções, incluindo diagonais e espelhamentos nativos; demais4direções. SpawnVisitor da torre já usa Apply Ghosh; rota retail compartilhada cobre cidade e cenas. Retratos e trajes de piscina separados preservados.
- Tools/install_vivian_hd.py e install_remaining_residents_hd.py empacotam a arte; split de install_patty_hd ganhou count opcional para última linha incompleta sem mudar chamadas existentes. Tools/check_remaining_residents_hd.py verifica atlas, alpha, hashes, clips e evidências Editor.
- Import dos5atlas passou; 2304 seleções ponderadas,20trocas de modo preservando tempo/clip/material/MPB/seated/renderer,10guards e5rotasApplyBank reais/idempotentes passaram.48rendersGPU Classic/HD com erro máximo2px. Nico/Selfi/Patty regressão passou. Offline186poses/alpha/limites/hash/ZIPCRC passou. Compilação e Console atuais0erros0warnings, sem Play/PlayerPrefs. Aparência na partida não foi testada. Documentation/<Nome>RedesignedSprites.md e Validation/<Nome>HD contêm detalhes.

## Cherrl with shawl / Chappy / recovery — 2026-11-30

Completed the previously omitted alternate banks: cheril_window21poses (shawl), cheril_bed21poses (holding gray Chappy rabbit plush), cheril_recovery25poses. Native TOWN.BIN initializers0x48964/0x489ac/0x489fc and tables0x800d55a0/55a8,55e8/55f0,5624/562c retained in the JSON source metadata. Authored HD artwork from native references, same identity as the approved hat version.

Each bank is loaded only via the Reimagined retail allowlist. Existing CherrlWindow and CherrlWalk scene bank switches are unchanged.67poses/36nativeclips/4directions;432pxcells/6xPPU/native ground anchors. Sources, frames, PNG/JSON/GIF/ZIP, provenance and validation: ArtExperiments/CherrlShawlHD, CherrlChappyHD, CherrlRecoveryHD. Native reference grids: ArtExperiments/CherrlHD/Variants-v1. Tools/install_cherrl_hd_variants.py and check_cherrl_hd_variants.py reproduce packing/checks.

Validation:3imports,1152weighted selections,12style switches,6legacy guards,3actualApplyBank/idempotence,24GPUrenders(max2px Classic/HD bounds),14cross-bank transitions in both styles without duplicate renderers; alpha/nativehash/ZIPCRC passed. Compilation0errors0warnings,currentConsole0errors0warnings. Historical UnityConnect token exchange service exceptions occurred outside this code; no new game errors. No Play Mode/saved game test.

## 2026-11-30 — Auditoria cobertura monstros HD

Elenco regular45 + Frog/Beldo coberto por51paresatlas válidos e rotasHD; Takopoo separado. Falta criarSoilclawarcade; integrar novas correçõesKewnev2/Trollv2-v3; validarKid/Dragon/Barong/Frog/Takopoo noEditor. Ver Documentation/MonsterHDCoverageAudit.md e Validation/MonsterHDCoverage/audit.json. Auditoriaestática,sem mudançasruntime/arte,nemPlay. Itemantigo paletasHANDOFF desatualizado; rota genérica atual e48x4LUTs existentes.

## 2026-11-30 — Guy, Wreath e Weedy HD

Imagegen criou129poses:Guy60(8direções),Wreath24(8direções nativas com pointers repetidos),Weedy45(4direções). Referências: atlasretail extraído e retratosAccepted. Novasfolhas eJSON sobResources/Reimagined/Town/Residents/Retail/gy,rees,wedy,allowlistRetailTownResidentSpriteView.Reimagined;Classic e retratosintactos. FonteGuyregister0x49940/state0x800d5d18/5d20;Wreathinit0x49e8c/tables0x800d600c/6014;Weedyinit0x4fed8/tables0x800d72fc/7304.

12clips porbanco/ticks/loops/IDs originais preservados,432pxcells compadding24. Guy source96 escala4PPU106.6667;Wreath/Weedysource64 escala6PPU160. Ferramenta install_remaining_residents_hd ganhou parâmetros opcionais scale/width_scale/height_scale mantendo defaults antigos; Guy calibrou largura+4% ealtura+1.5% pela comparaçãoGPU,âncora nativapreservada. Tools/install_family_hd.py/check_family_hd.py;ArtExperiments/<Nome>HD/FullSheet-v1(rawPNG,originais,129individuals,GIF,ZIP,prompts,alignment,hashes). Somente bancos de campo; stills separados WreathResting/Newborn do prólogo permanecemfora dafolha.

Editorisolado:3imports/1920weighted/12modos/6guards/3ApplyBank e idempotência/40GPUrenders<=2px passaram. Offline129alpha/limites/clips/hash/ZIPCRC;compile e Consoleatual0errors0warnings. SemPlay/PlayerPrefs. Documentation/<Nome>RedesignedSprites.md eValidation/<Nome>HD registramevidências;visual na partida não testado.

## 2026-11-30 — Fechamento das pendências HD

- Soilclaw criado/integrado:10poses/3clips nativos/512cells/192PPU. Primeiro atlas2560 excedeu limite de import observado2048; repack1536x2048 mantém512cells e evita redução. Import/4stylechanges/ink/time/clip/visualreuse e6GPU<=1px passaram;offline10alpha/registro/hash/ZIPCRC. Criados install_soilclaw_hd.py/check_soilclaw_hd.py,Validation/SoilclawHD,Documentation/SoilclawRedesignedSprites.md.
- Kewne FullSheet-v2-aligned instalado via install_kewne_hd.py:100poses normalizadas com reajuste técnico do pivô porvista para preservar a âncora de chão da versão anterior.243PPU/100rects/ações/ticks mantidos;896weighted/48action-directions/8facings/4modes/4palettes/3heightattacks/carry/status/town/frog-hide passaram;48GPU renders revisados.
- Troll repack FullSheet-v2-integrated usa sword-actions Corrections-v3 e bow-actions/bow-walk Corrections-v2(bestas).Fontesv1 e correções preservadas. install_troll_hd.py instala4sets200poses,masks/LUTs;4480weighted/280actions/40facings/10modes/20palettes/5equipment e24GPU passaram. Runtimepixels de100Kewne+200Troll conferidos contra cels corrigidos;ações/ticks iguais ao backup. Tools/check_hd_completion.py;backup ArtExperiments/HDCompletion/backup.
- Kid/Dragon/Barong/Frog:Import,Validate,Render,Defeat passaram;cada896weighted/56actions/8facings/4modos/4paletas;GPU<=1px. Fade16ticks preservado(20ticks/hopKid). Offlinealpha/bounds/hash/ZIPCRC passou. Takopoo9frames/4style/ink/clip/leaks eSoilclawHDregressão passaram;offline passou. ValidadoresKid/Dragon/Barong/Troll atualizaramguarda de espécie semHD de24/20(agoraHD)para55(não suportada). Não mudou código de jogo.
- Compile eConsoleatual0errors0warnings;semPlay/PlayerPrefs. CLI/exceções intermediárias de validadores/import foram corrigidas e repetidas com sucesso. Auditoria/HANDOFF/índice/grafo atualizados. Revisão da aparência dentro da partida continua com o usuário.

## 2026-11-30 — Jovem Nico e jovem Koh HD no redesigned

Imagegen gerou13posesYoungNico e8YoungKoh a partir dos bancos nativos autenticados (TOWN.BIN register0x4eecc/0x4f134,tables0x800d6df8/6e00 e0x800d6e90/6e98). Mantidas roupas infantis,12clips porbanco,pointers repetidos laterais,4direções/ticks/loops/IDs nativos; sem inventar vistasfrontais/traseiras.

PNG/JSON em Resources/Reimagined/Town/Residents/Prologue/YoungNico eYoungKoh. RetailTownResidentSpriteView.Reimagined allowlist eResidentArtPath estendidos para o pathPrologue, preservando reloadinplace ePPU original48.432pxcells com24pxpadding/scale4/192PPU;largura+3.5% calibrada peloGPU para compensar contorno suave. Fonte96/cels egrounding preservados via pivôtransformado. TownCharacterSpriteView já usaAssetMode.Load econtinua como entrada; prefabs,adultos eClassic intactos.

ArtExperiments/<Nome>HD/FullSheet-v1 contém raw/originalrefs/21individuals/GIF/ZIP/prompt/hashes/alignment. Tools/install_prologue_children_hd.py/check_prologue_children_hd.py. Documentation/<Nome>RedesignedSprites.md;Validation/<Nome>HD. Graph_explorer confirmou rota StagePrologueChildhood eusoYoungKoh na bênção/chuva.

Editorisolado:2imports/768weighted/8modos/4guards/2rotas reais TownCharacterSpriteView comPPUcopiado dosprefabs e idempotência/16GPU<=2px passaram. Offline21alpha/bounds/clips/hashes/ZIPCRC passou. RegressãoNico384weighted passou. Compile/Consoleatual0errors0warnings,semPlay/PlayerPrefs. Não testada a sequência inteira dentro dapartida.


## 2026-11-30 — Koh no estilo de Patty e Guy
136 poses de locomocao refeitas com imagegen e integradas somente ao Redesigned. Referencias: Patty poses-contact, Guy preview e Koh v12 aprovado. Nova arte em ArtExperiments/KohWalkHD/FullSheet-PattyGuy-v1, com fontes, prompts, atlas, GIFs, validacao e backup da antiga HD. Tres botas cortadas na geracao foram resolvidas com nova linha sudeste desenhada por imagegen, recortada/alinhada tecnicamente. Mantidos layout192px/17x8, PPU160, taxas8/10, JSON e recursos Classic. Ataques e acoes especiais existentes preservados. Editor importou3264x1536; Validate8Directions passou544 selecoes/136sprites,8direcoes, ciclos completos,4trocas estilo, equipamento/level-up e cache. Sem Play/PlayerPrefs; nao testado numa partida.


## 2026-11-30 — Correcao da alternancia dos pes Koh HD
O teste anterior544selecoes verificava indices, nao anatomia. A folhaPattyGuy-v1 frontal tinha sempre a mesma bota a frente. Imagegen refez64poses-chave de caminhada/corrida, estudos frontal/traseiro e diagonais separados; quatro poses por ciclo mantidas dois ticks cada nos128slots de locomocao. Oitoidle permanecem intactos. Nao afirmar128posesunicas ou oito desenhos novos por ciclo. Layout17x8/192px/160PPU e taxas8/10 preservados, Classic e acoes especiais inalterados.
Tools/install_koh_alternating_gait.py alinha cabeca/base, preserva escala por linha e valida limites. Checagem de profundidade das botas frontal/traseira passou4ciclos: valores positivos e negativos, incluindo caminhadafrontal +28/+22/-28/-22px. Editor import3264x1536 e Validate8Directions544selecoes/136sprites/4trocas/8equipamentos e levelup/cache passaram. Sem Play/PlayerPrefs; nao validado em partida. Quatro poses principais limitam a suavidade frente a uma animacao autorada com oito desenhos. GIFs e folhas numeradas em ArtExperiments/KohWalkHD/AlternatingGait-v2; backupHD anterior preservado.


## 2026-11-30 — Grandpa e Aunt HD
Integrados bancosgigi/obasan (TOWN.BIN0x49740/0x4D314; tabelas0x800D5AC8/5AD0 e0x800D66E8/66F0),21quadros cada/24clips/4direcoes,160PPU soRedesigned. Grandpa corrigido apos usuario indicar que nao usa oculos escuros: olhos visiveis emfrente/lado, bengala anatomicaesquerda consistente;4poses frontais de caminhada separadas;IDsidle3/4 reusamneutral2. Aunt coque unico corrigido, alpha residuallimpo semremoveraventalbranco.
SeisRainCastHDstills e manifesto cobremprologo/fallback comcanvas6x e mesmaaltura;Classic/piscina/retratospreservados. Homecominggrandpa usa outro bancosilverpreexistente:naoalterado. Tools/install_elders_hd.py/check_elders_hd.py;Documentation/GrandpaRedesignedSprites.md/AuntRedesignedSprites.md.
Editor768weighted/8modos/4guards/2ApplyBankidempotentes/16GPU<=2px e6decodesmedia/12selecoes passaram. Offline42alpha/atlas/nativehash/clips/ZIPCRC passaram,compile/Consoleatuais0erros0warnings. SemPlay/PlayerPrefs;naotestado empartida/cenacompleta.


## 2026-11-30 — Silver HD azul-claro
# Silver HD azul-claro

Variante de cor do GrandpaHD solicitada pelo usuario; roupa verde trocada por azul-celeste via imagegen. Versao azul-royal inicial rejeitada por ser escura; final `exec-ff971bd7-0c8e-409a-b7b5-e3e197f4befb.png`. Rostos/olhos visiveis, bengala, mangas brancas e demais cores mantidos como referencia.

Banco `silver`, F_act_silver slot21/TOWN.BIN0x4EAF0, tabelas0x800D6C4C/6C54, CLUT576.21quadros/12clips/4direcoes, ticks e grounding nativos. Overlay em Resources/Reimagined/Town/Residents/Retail/silver;3456x1296/celulas432/160PPU. AllowlistHD reconhece silver, troca de estilo preserva estado. Rotas usam Apply(instance,"silver"); homecomingGrandpa usa esse banco preexistente e recebe a variante azul. RaceLobby remapeia race_silver para race_host/der; esse outro atendente nao foi alterado. Nao existem aliases construction_silver/race_silver em BankFor; teste passou apenas com a rota silver real.

Grandpa verde gigi e Classic silver preservados por SHA256, assim como seus JSONs. Sem alteracoes em retratos ou roupa de piscina. Fontes/PNG/JSON/21quadros/GIF/ZIP/prompts em ArtExperiments/SilverHD/FullSheet-v1. Tools/install_silver_hd.py e check_silver_hd.py permitem reproduzir/validar.

Editor: import3456x1296/12mips,384selecoes ponderadas/4trocas/2guardas de bancos/Apply real removendo SilverSpriteView/idempotencia/8rendersGPU passaram; limitesHD ate2px do Classic. Offlinealpha/atlas/clips/sourcehashes/protectedhashes/ZIPCRC passaram. Compilacao eConsole atuais semerros. SemPlay/PlayerPrefs; nao testado em partida.


## 2026-11-30 — Jorda e Fon HD
Bancosyoda/fon33+36quadros/24clips4direcoes integrados soRedesigned,160PPU;native tables0x800D53C4/53CC(init0x47EA8) e0x800D5A50/5A58(init0x49698). Arteimagegen comretratosaprovados/posesnativas;Jorda sobrancelhaslongas/cajadoespiral/roupadourada, Fon cabeloazul/oculosverdes eacoessemoculos. Normalizadorcabeca opcionaldesativadoJorda paraevitarconfundir cajadocomcabeca, altura1.015/ancora2px;defaults dosoutros bancos preservados.
PlacePrologueActor(jorda) aplicaHDna rota antesprimitiva somenteRedesigned;testeisolado realHD/Classic/colliders passou. Editor768weighted/8modos/4guards/2ApplyBank/16GPU<=2px passaram;69alpha/hash/clips/ZIPCRCpassed;Patty384regressaopassou. CLIinitialtimeoutnaodescartouresultado, repeticaofinalpassou. SemPlay/PlayerPrefs/partidacompleta. Documentation/JordaRedesignedSprites.md/FonRedesignedSprites.md;Tools/install_jorda_fon_hd.py/check_jorda_fon_hd.py.


## 2026-11-30 — Master e Coppe HD
Bancosmamonoya/koppe21+21quadros/24clips4direcoes integrados soRedesigned,160PPU. FontesTOWN.BIN0x4D6E0 tabelas0x800D6824/682C e0x49E44 tabelas0x800D5F68/5F70. Arte imagegen guiada porposesextraidas eGuy/Patty, roupa/corposrobustos originaispreservados, Coppecomtoquealto. Allowlist recursosHD eeventoreload existente,semnova arquitetura. Apply comIDsmaster/coppe reais validado,idempotencia/rendererunico.
Editor768weighted/8modos/4guards/2Applyreais/16GPU<=2px;offline42alpha/atlas/clips/nativehash/ZIPCRC ePatty384regressao passaram. CompileConsole0erros0warnings;semPlay/PlayerPrefs/partidacompleta. Tools/install_master_coppe_hd.py/check_master_coppe_hd.py;Documentation/MasterRedesignedSprites.md/CoppeRedesignedSprites.md.

## 2026-11-30 — Barry e irmãos Kim HD

- Built-in imagegen generated Barry/Big Kim/Little Kim21poses each using original native banks and Master/Coppe painted HD style. Installed only under Reimagined/Town/Residents/Retail bary/kimani/kimotouto; all native clips, ticks, grounding and source metadata retained;160PPU/432cells/3456x1296. Individual poses, GIFs, prompts, accepted sources, hashes and ZIPs in ArtExperiments/<Name>HD/FullSheet-v1; combined preview ArtExperiments/BarryKimHD/preview.png.
- RetailResidentBanks maps kim_big/kim_little; Barry/gym_barry already use bary through SpawnStoryResident. ApplyNativeMinigameResident now gives gym Kims distinct KimBig/KimLittle aliases. Classic aliases are byte-identical copies of existing Kim atlas/JSON, imported with native settings and NPOT None; native Kim assets not changed. Aliases retain gym3clips and original pivot: all21minigame cels verified pixel-identical to retail with padding(32,58), HD pivot-from-top276. The view resolves aliases on style changes, so no loss of clip or presentation state.
- Tools/install_barry_kim_hd.py and check_barry_kim_hd.py; Validation/BarryHD,KimBigHD,KimLittleHD. Editor1152weighted normal +192gym,20mode switches,10legacyguards,3Apply routes and4actual gym routes,40GPUrenders with <=2px Classic/HD bounds passed. Offline63alpha/bounds/atlas/hash, alias byte identity, native clips and ZIPCRC passed; Patty384weighted regression passed. Compile0errors/0warnings; currentConsole0errors/0warnings.
- All tests used inactive isolated objects/PreviewRenderUtility, never Play or saves. No complete live-scene/play validation. Pool costumes and portraits remain separate, unchanged resources. Painted facial/detail interpretation is authored; original source provenance remains in each JSON. Documentation/BarryRedesignedSprites.md,KimBigRedesignedSprites.md,KimLittleRedesignedSprites.md. CODE_INDEX regenerated; dependency graph refreshed after route adjustment.

## 2026-11-30 — Tonka e Pen HD

Built-in imagegen generated21poses each from original native banks tonka (F_act_tonka slot24,init0x4d800,tables0x800d6824/682c) and pen (slot14,init0x4fd70,tables0x800d7238/7240), in recent Master/Coppe painted style. Tonka generation required a second imagegen pass to remove residual white matte; final accepted source has zero-alpha background. Technical packing only via Tools/install_tonka_pen_hd.py; all native12clips4directions/ticks/source/grounding preserved,432pxcells/3456x1296/160PPU.

Installed PNG/JSON onlyResources/Reimagined/Town/Residents/Retail/tonka andpen; added2names to RetailTownResidentSpriteView.Reimagined allowlist. Existing RetailResidentBanks.Apply routes tonka andconstruction_pen already handle actual spawn. No class/route refactor; no graph rebuild necessary for an allowlist-only extension. Original asset hashes unchanged. Artifacts/prompts/raw/GIF/ZIP in ArtExperiments/TonkaHD/FullSheet-v1 andPenHD/FullSheet-v1;preview ArtExperiments/TonkaPenHD/preview.png.

Editor768weighted/8mode switches/4legacyguards/2actualApply routes/16GPU<=2px passed;offline42alpha/atlas/bounds/sourceSHA/nativeclips/ZIPCRC passed viaTools/check_tonka_pen_hd.py. Compile/currentConsole0errors0warnings. CODE_INDEX regenerated. Tests isolated inactive objects andPreviewRenderUtility,neverPlay/saves;complete live-scene visual review not performed. Painted detail interpretation authored; costumes/colors/views follow originals. Documentation/TonkaRedesignedSprites.md andPenRedesignedSprites.md.

## 2026-11-30 — Chero HD

Generated28poses with built-in imagegen using native serohiki and Master/Coppe style. F_act_serohiki slot37,TOWN.BIN initializer0x51fa8,tables0x800d7c7c/7c84. Green hat/cape and cello/bow preserved; authored detail interpretation. Second generation fixed firstrow hat crop and stray speckles; technical alpha/crop/anchoring only,head normalization disabled for instrument silhouette. Accepted source/prompts/individuals/GIF/ZIP in ArtExperiments/CheroHD/FullSheet-v1.

Overlay Resources/Reimagined/Town/Residents/Retail/serohiki.png/.json3456x1728/432cells/160PPU;allowlist only,existing chero Apply route retained. Native28IDs/12clips4directions/ticks/grounding/source retained;Classic hashes unchanged. Tools/install_chero_hd.py/check_chero_hd.py,Documentation/CheroRedesignedSprites.md,CODE_INDEX regenerated. No importantclass/refactor so graph rebuild unnecessary.

Editor384weighted/4modes/2legacyguards/actualApply/idempotence/8GPU<=2px andoffline28alpha/atlas/clip/hash/ZIPCRC passed. Compile0errors0warnings,currentConsole0errors0warnings. NoPlay/saves or complete live-scene review;all tests inactive isolated objects andPreviewRenderUtility. Concert music/dialogue unchanged.


## 2026-11-30 — NPCs restantes HD

71 bancos Retail (1419 poses) e nove aliases arcade/cassino (183 poses) integrados somente Redesigned: hunters1–5, crianças, atendentes, moradores e piscina.48fontes imagegen novas, SlotAttendant especial e reutilização apenas entre bancos nativos pixel-idênticos. RetailTownResidentSpriteView.Reimagined amplia allowlist/paths; clips/ticks/source e Classic SHA256 preservados. Ferramentas install_remaining_npcs_hd.py, install_npc_minigame_hd.py, install_slot_attendant_hd.py, check_remaining_npcs_hd.py.

Editor isolado sem Play:20730 seleções ponderadas,320 trocas de estilo,640 renders GPU com bounds<=2px,71 ApplyBank idempotentes e nove rotas do helper nativo Arcade/Casino. Offline alpha/limites/atlas/hash/clips passaram; compile e Console atuais zero erros/avisos. Minigames corrigidos na validação para usar IDs idle nativos e importar JSON novo; SlotAttendant registrado pelos bounds nativos. Arte é interpretação HD baseada na extração, não dado HD original. Não testado na partida. Documentação completa Documentation/RemainingResidentsRedesignedSprites.md; evidências Validation/RemainingResidentsHD/summary.json.


## 2026-11-30 — Soilclaw orientação no arcade

Soilclaw no arcade agora olha para o centro fixo dos quatro buracos(12.5,11), sem seguir Koh. ArcadeOriginalSpriteView seleciona cadeia nativa frontal idle ou traseira emerge pelo facing relativo à câmera; reaction usa as poses que levantam a cabeça, espelhadas para o lado interno, com apresentação imediata. Classic e Redesigned. Editor isolado:4buracos×2estilos passaram vista de surgimento,4frames de golpe,espelhamento e recuperação;semPlay/saves. Compilação semerros/avisos. Primeiroeval excedeu30s enquantoEditor indisponível;status voltouready e execução120s passou. Evidência Validation/SoilclawFacing/result.json. Não testado em partida.


## 2026-11-30 — Reset de zoom antes de acordar

Retorno da torre restaura _cameraZoom=1f em LoadInterior antes de AdoptInterior e PlayWakeUp. returnedFromTower.HasValue cobre fuga/sucesso e derrota; entradas normais mantêm zoom. Snap já existente em PlayWakeUp aplica distância padrão sem interpolação residual. Compilação Unity0erros0avisos; sem Play/saves, transição não executada em partida.


## 2026-11-30 — Roleta: prêmio e câmera

Roleta:TickCasinoCoins passou a apoiar moedas no MeshCollider da roda(+.15), evitando que prêmios fiquem escondidos no piso interno. Editor isolado com malha real confirmou aposta1000=>6000/3000/2000 e moedas visíveis após60ticks. Nova partial CasinoCamera prepara triângulos verticais da sala e limita câmera antes das paredes;240combinações testadas,61oclusões reproduzidas/corrigidas e outras salas preservadas. Compilação0erros;1warningUAC0005preexistente em PipelineDisconnectedResponseTests.cs;Console atual0erros. SemPlay/saves. Local exato de tela preta do usuário ainda não identificado: proteção resolve a oclusão geométrica reproduzida. Documentation/CasinoRouletteFixes.md;Validation/CasinoPrizes.


## 2026-11-30 — Trap rooms conforme PDF

PDF fornecido Azure-Dreams-trap-rooms.pdf lido(4páginas) e página2 renderizada. RetailFloor.Feature já usa4/256por sala com lock1/2/4; RoomTraps era ignorado no runtime. TowerItemTrapManager.SpawnTraps agora consome os registros antes de traps normais, mapeia17IDs reais, preserva limite32 e salas maiores que orçamento normal; descarta conflitos sem reroll. RetailTowerFloor.TrapRoom passa a descartarIDs6/19(raridade3) e marcarTILE_HAS_OBJECT0x20 para impedir sobreposição. Tipos/raridade/nome extraídos do SLUS_006.14 RAM0x80072CD0,20x12bytes; manifest/sourcehash em Validation/TrapRooms/source.json. PDF arquivado Documentation/References;nota Documentation/TrapRoomProbabilities.md. Editor1024conteúdos/4bombrooms/9locks/17runtimeKinds passaram após usuário sairPlay;nenhum save/Play controlado. Compilação0erros0avisos. Probabilidade de spawn por sala preservada exatamente;sem percentuais arbitrários por andar. Não reproduz bugs de traps em paredes/visãoBeldo. Regressão TowerItemTrapManagerTests:20/20 passaram. Test runner inicialmente bloqueado por modal Scene(s) Have Been Modified; usuário fechou; execução assíncrona final passou.


## 2026-11-30 — Monster Den original

MonsterDen runtime consumia sorteio independenteSystem.Random1/256por sala, ignorando Retail.Dens e lock1/2/4. Agora usa trigger e Size+1 originais. Quantidade nativa min(area/4+bonus0..7,28)+1(max29); spawn tenta16pares de coordenadas por monstro e perde tentativa semtileválido, emvezde seleção garantida da lista livre. Evita atores existentes(CreatureAt),Koh,familiar,NPC e terreno sagrado; permite tiles com item/trap como máscara nativa0xB700. Fontes generate.c initialize_random_room_slot/choose_random_region_feature e effect/trap.c advance_monster_den_sequence. Exceções31/fixos preservadas. Não emula falhas de alocação/nós do PS1. Editor40andares/1dennativo e2048cálculos de quantidade passaram;compile0erros0avisos;semPlay/saves. Validação de spawnvisual em partida não realizada. Documentation/MonsterDenOriginal.md;Validation/MonsterDenOriginal/result.json.


## 2026-11-30 — Sala inteira no minimapa

UpdateMinimapTerrain revela sala inteira e borda caminhável das portas ao entrar;remove guarda de primeira revelação para que novas células de terreno em sala conhecida também apareçam ao mover. Demais salas e corredores distantes continuam ocultos. TowerGameController.MiniMap.cs. Compilação validada;semPlay/saves. Fluxo de salas já existia, alteração corrige bordas e atualização posterior.


## 2026-11-30 — Soilclaw direção original/HUD/fundo

Soilclaw arcade:direção corrigida pelo índice nativo(typeA0<2 flipX,parbackD800F7DD4/ímparfrontD800F7DFC,reactionD800F7D64), substitui inferênciacamera anterior. SetSoilclawSlot emArcadeCreatureView/OriginalSpriteView e chamadaBeginArcadeGame. HUD390x60 inferior emvez450x108superior. MaterialexclusivoSoilclawSprite.shader Transparent+10/ZTestAlways impedeplacaspretas cobriremfileiras;limite:Soilclawrenderizaàfrentedageometriaeminijogo.8casosClassicHD/32hitframes/flip/recoverypassaram;GPU548pixelsvisíveiscomblocopretoàfrente/shader0erros.Compile0erros0avisos,semPlay/saves. Documentation/SoilclawArcadePresentation.md;Validation/SoilclawFacing.


## 2026-11-30 — Aura Bike summon hint
Added English and Portuguese T-to-summon instructions to the Aura Bike description in Resources/Town/GeneralStore/catalog.json. JSON parsing passed; no gameplay behavior changed or Play Mode used.


## 2026-11-30 — Visitante HD exclusivo no Redesigned
Arcade visitor uses new imagegen21pose sheet: no sword/sheath, charcoal cat-ear beanie, large smile and friendly eyes requested by owner. Native nikotiti timing reused; this costume is a requested redesign, not original PS1 evidence. SetupArcade attaches ArcadeVisitorArtView; Classic model NicoDad and states restored on style change/disable. No assets of Nico dad changed. Tools/install_visitor_hd.py packs432px cells/3456x1296; resources onlyReimagined/Town/Residents/ArcadeVisitor. ArtExperiments/VisitorHD/FullSheet-v1 stores raw/prepared/frames/GIF/JSON/hashes/prompts. Editor validation296weighted/4swaps/21frames/12clips passed; offlinealpha/bounds/nativeclips/originalhash passed. Compile0errors; Console0errors/1pre-existingUAC0005. Initial test expected prefab-attached adapter and failed; corrected fixture to runtime AddComponent like SetupArcade, rerun passed, temporary clone removed. No Play/PlayerPrefs. Documentation/VisitorRedesignedSprites.md.


## 2026-11-30 — Cherrl exterior window flicker and low opening
Confirmed captured town source has dark recess plane x14..15/y0..2/z56, coplanar with lower facade wall, plus window atz56.0078; baseline isolated render shows black rectangle at streetlevel. Existing Cherrl anchor was at neighboring window x17.5. New partial CherrlFacade removes exactly8conflictingtriangles from private mesh and builds9single-sided quads with double-sided shader, no duplicate/coplanar-overlap surfaces. Base rises to1.50/sill1.50..1.58, opening1.58..2.79, backingz55.94/actor56.06/frame56.10; dimensions chosen as remake repair, not claimed nativevalues. OriginalOBJ/prefab/textures unchanged. RetailTown calls repair after construction inbothstyles; StoryActors uses correctwindow side andCherrlWindow anchor14.5/droporigin2.2. Existingquest/dialogue/pickuppath retained.
Validation/CherrlWindow: source-faces.json, baseline/after PNG,12GPUviews(3angles×2styles×2banks),contact.png; Validate.cs passed bothstyles8removed/9quads, source preservation, no degenerate/duplicated/cop lanar overlap, bounds/anchor/drop/idempotence/wrongtown guards. Initial fixture lost materialnames, countedindicesastriangles, and serializedVector3normalized; fixtures corrected and rerun passed. Compile/currentConsole0errors0warnings; earlyimporthadpreexistingUAC0005. Isolated inactivecontrollers only, noPlay/PlayerPrefs. Documentation/CherrlWindowFacade.md; index/Graphify updated.


## 2026-11-30 — Mushroom HD and bowling replacement
29imagegenposes/6nativeclips installed onlyReimagined BowlingPins. Bowling primitives replacedwithArcadeOriginalSpriteView16pins/2lanes; Classicoriginal/HDoverlayswitch, idle/hitnativeclips,scorephysics retained. Tools/install_mushroom_hd.py; ArtExperiments/MushroomHD; Documentation/MushroomRedesignedSprites.md. Offline29alpha/bounds/hashes/nativeclips andEditor46weighted/4styles/actual16spawn passed. Initial testEditModeDestroyerrorsfixedCreatePrimitive lifecycle guard, rerun0newConsoleerrors;compile0errors0warnings. UserexitedPlay, noPlay/saves.


## 2026-11-30 — Restaurant walls and usable doorway
NewRestaurantCollisionpartial adds frontspansx9..17/18..34,z19 aroundnativeexit17.5,18.5,continuousrearwallz9 closeswindowgaps; existing sidewalls/divider/furniture retained. AdoptInteriorhookafterCollisionFootprints. UseskinematicTownPositionOpenfootprints,notPhysXalone. Editor97wall/20doorprobes radius.30/3spans/wrongroomguard passed; compileConsole0errors0warnings. NoPlay/fulltransitiontest, noownerstate/saves. Documentation/RestaurantWallCollision.md;Validation/RestaurantCollision/result.json.

## 2026-11-30 — Porta do teatro removida
PlaceRetailFacadeDoors (TowerGameController.RetailTown.cs) deixa de criar a folha da porta do projeto theater em ambos os estilos. TryConstructionEntrance e EnterConstruction mantêm o acesso ao interior independentemente da folha. Compilação Unity passou sem erros ou avisos. Não testado em Play; nenhuma partida ou save alterado.


## 2026-11-30 — Roost HD parado de braços cruzados
Substituído somente Resources/Reimagined/Town/Residents/Retail/roost.png por três vistas imagegen com braços cruzados e ambos os pés apoiados. Atlas3456x432/cells432, pés y330, JSON/pivôs/cadência preservados; Classic intacto. Backup/prompt/preview/validation em ArtExperiments/RoostHD/CrossedArms-v1. Tools/install_roost_crossed_arms.py reproduz packing. Editor validou import/configuração/recorte432 e160PPU sem Play; compile/Console0erros0avisos. Arte de pose solicitada, não extração original.


## 2026-11-30 — Monster Hut: referência de luz rejeitada
Tentativa usou erroneamente Tower/SummoningSheet (OpenBag); usuário confirmou que não é o efeito dos monstros guardados. Todas as alterações de integração desta tentativa desfeitas, Summoning.cs restaurado e novos recursos/componente/metas arquivados fora de Assets em ArtExperiments/HutLightHD/Rejected-OpenBag. Nenhum efeito HD novo instalado. Não há fonte própria confirmada: símbolos Fc_koya0=141 e FNO_koya_into_exe=179/0x800C1BA4 encontrados, implementação visual não localizada; capturas hut de edifício não comprovam luz interna. Próximo: obter referência visual e rastrear captura RAM/VRAM na hut antes de extrair Classic e gerar HD. Não tratar testes da tentativa como validação do pedido.


## 2026-11-30 — Aura hut adiada e luz azul reservada
Usuário forneceu captura da aura correta: cilindro translúcido com bandas cromáticas ascendentes. Pediu deixar verificação para depois e guardar luz azul para futura animação de tirar familiar da bag. Captura/rascunhos não integrados em ArtExperiments/HutLightHD/ChromaticAura-draft; código/shader movidos com metas para fora de Assets. Fonte azul e packing experimental copiados para ArtExperiments/FamiliarBagLightHD, README define uso futuro. Dois itens abertos no HANDOFF; nenhuma nova aura instalada; índice regenerado. Nenhuma partida executada.


## 2026-11-30 — Isaac recomenda Roost após os moinhos
IsaacStory em TowerGameController.TownStories.cs: ramo WindmillQuestCompleteFlag agora mostra texto inglês exato solicitado, em duas falas consecutivas, agradecendo pelos moinhos e indicando Roost com trocadilho final. Tradução portuguesa incluída pelo T/StoryTalk existente. Flag e progresso preservados. Compilação sem erros, warning UAC0005 preexistente; sem Play.


## 2026-11-30 — Aura HD da Monster Hut concluída
StoredFamiliarAura.cs + StoredFamiliarAura.shader, material Resources/Reimagined/Town/MonsterHut/Aura.mat e integração AddStoredFamiliarLight em Summoning.cs. Cilindro3D1.1x2.5 com bandas cromáticas ascendentes, filamentos leves e fade superior; reconstrução baseada na captura/descrição do usuário, valores inferidos, não extração nativa. Só Redesigned; Classic mantém sprite anterior e correção autêntica continua aberta. Billboard Classic isolado em filho para não inclinar cilindro; inverse parent scale preserva ovos. Animação por shader sem Update C#. Editor rota real3escalas/12trocas/12renders distintos/sem erros shader passaram; GIF em Validation/HutAuraHD. Compile/Console0erros,1warningUAC0005 preexistente; sem Play/saves. Luz azul continua guardada exclusivamente para futura animação bag. Índice atualizado.


## 2026-11-30 — Kewne HD ciclo suave e escala corrigida
Locomoção40slots substituída por20poses imagegen GentleFlight-v3 (5vistas/4fases). Perfil19–23 antes mudava corpo inteiro para horizontal; agora mantém postura e asas pequenas. Frente/perfil registrados por cabeça/pés e largura do capacete; pesos HD uniformes6ticks evitam holds irregulares. Atlas/JSONReimagined atualizados, pivôs243PPU e60celsoutras ações intactos; Classic/retratos preservados. Tools/install_kewne_gentle_flight.py eíndice atualizados; fontes/prompts/backups/GIF/medidas em ArtExperiments/KewneSpriteHD/GentleFlight-v3. Editor import100sprites896weighted48presentation8facings4swaps eguardas passaram após usuário sairPlay; sem conduzir partida/saves. Compilação semerros.


## 2026-11-30 — Aura HD80%mais forte e pad completo
StoredFamiliarAura radius1 (antes.55), diâmetro2tiles do círculo claro; StoredFamiliarAura.shader multiplica alpha final por1.8 incluindo filamentos/base. SóHD. ValidateHutAuraHD adicionou guarda bounds2x2 epassou3scales12swaps12renders; compilação0erros0warnings,semPlay.


## 2026-11-30 — Aura alinhamento/claro/força em validação
Alterado StoredFamiliarAura para separar coluna HD da transformação do familiar: AnchorAt posiciona em mundo no piso+.015 e rotação identidade. Summoning chama AnchorAt; Classic permanece no filho anterior. ShaderRGB1.3 (30%mais claro), alpha2.7 (mais50%sobre1.8). Fixture testa âncora com alvo rotacionado. Validação pendente: usuário emPlay; NoPlayguard abortou. Recompile respondeu compilationFailed true sem lista de erros, verificar após saídaPlay antes concluir. Índice atualizado.


## 2026-11-30 — Aura alinhada: retomada de validação
Recompile confirmou failed=false,0erros/0warnings. Validation/HutAuraHD/Validate.cs ainda abortou no guard No Play validation após usuario informar pronto. Nenhum teste de alinhamento novo passou; result.json anterior permanece de17:47. Precisa sair dePlay e executar fixture/Console. Documentação atualizada sem alegar validação concluída.

## 2026-11-30 — Teleportes casa e Monster Hut nível 3
TowerGameController.KohHome.cs: HutLinks[2]=(67.5,0,9.5), centro do quad3248 em Interior_03_koh_house_3/geometry.json (x67..68,z9..10). HomeEntry hutindex2=(26.5,0,9.5), quad536 em Interior_27_monster_hut_4x4/geometry.json (x26..27,z9..10). Corrige marcador visual e gatilho juntos; chegada continua2tiles para dentro, evitando retorno imediato. Outros níveis preservados. Conferência dos quads passou, recompile compilationFailed=false0errors0warnings e Console0errors0warnings. Sem controlar Play; revisão visual na partida não executada.

## 2026-11-30 — Shiela fora do tablado
SetupFortuneHouse em TowerGameController.FortuneHouse.cs reposiciona Shiela de16,12 para(16,2+TownActorFootOffset,12.875). A borda do deck capturado termina z12.75/y4 e a mesa começa z13; NPC fica no piso inferior y2 entre ambos, evitando sprite atravessar madeira. Aplica ambosestilos. Compile compilationFailed=false0erros0warnings; sem controlar Play. Aparência final em câmera do usuário ainda não revisada.

Console após compile: exceção em TickBowlingBall, TowerGameController.Bowling.cs:381 durante partida do proprietário; arquivo não alterado nesta correção. Não houve teste visual de Shiela.

## 2026-11-30 — Shiela: corrigida medida da borda
A tentativa z12.875 falhou conforme nova captura. geometry.json da FortuneHouse tem parapeito y4..4.7500032,z12.750016..13, além do piso. SetupFortuneHouse agora posiciona Shiela z13.125,0.125 à frente da espessura completa; y2+footOffset mantido. Checagem de triângulos confirmou limite13/folga.125; compilação0erros0avisos. Sem controlar Play e sem revisão GPU da câmera do proprietário; não alegar confirmação visual.

## 2026-11-30 — Refeições dos clientes do restaurante
Restaurant.cs extrai CreateRestaurantDish(dish,position), preservando _servedDish apenas para Koh. Nova partial RestaurantTables cria Dar prato0, Bet prato3, Hunter prato10+copo com bebida; altura.78 acima tampo capturado.7500032, x11.55/15.55/21.55,z13.5. AdoptInterior chama após moradores. Guard PattyAloneInRestaurant compartilha condição ShouldSpawnStoryResident; exige NPC presente/ativo. Pratos são modelos reconstruídos existentes, não gráficos nativos extraídos. Compile0erros/avisoUAC0005 preexistente. Geometria dos3tampos conferida. Teste factory isolado abortou NoPlay antes de criar objetos; sem controlar partida/saves. Revisão visual pendente. Índice regenerado e Graphify atualizado.

## 2026-11-30 — Cenas da conta do restaurante
PattyBill fuga agora chama PlayRestaurantBillEscape após EiEspere: libera cadeira/refeição, corre via corredorx18 atéHomeEntry e LeaveInterior, preservando dívida. PattyWashDishes intercala PlayRestaurantDishEscort antes da fala ao pai: Patty/Koh percorrem corredorabaixomesasz15.5, seguemcozinha juntoCoppe; Koh olha-Z para bancada e Patty restaura direçãooriginal. Nova partial RestaurantBillScenes; trava _restaurantMealAnimating com finally, recicla locomocao/run e StoryWalk, conserva falas/liquidaçãodívida. Rota/posição da pia são inferidas da cozinha/célulaCoppe, não movimento nativo extraído. Compile0erros0avisos; validação isolada bloqueadaNoPlay (partidaativa); não controlar partida/saves. Faltam conferir rotas/colisões/orientação na câmera e cenas emobjetosisolados foraPlay. CODE_INDEX regenerado.

## 2026-11-30 — Validação cenas conta concluída
Usuário saiuPlay, guardEditor confirmou. Testes isolados via script eval: fuga4trechos chega(17.5,0,18.5), entrega IEnumerator LeaveInterior sem executá-lo; escolta chega(30,0,13),facing-Z,callback/inputlivre. Com NPCPatty e ActorLocomotionView reais em objetosinativos:3213passos, corridaIsRunningNow, Pattydirection/enable restaurados, Kohidle ao fim passaram. Serving.cs regressão HDwalk/idle passou. Nenhuma dívida/PlayerPrefs foi escrita; flagdívida preservada no código, transição real de cena nãoexecutada. Console conferido; Graphify30113nodes atualizado. Correção na opção dívida anterior semdinheiro também entra escolta. Preview visual na partida nãoexecutado. Resultados em Validation/RestaurantBillScenes/result.json.

## 2026-11-30 — Guia Clay Halo, tabela e comandos de magias
Documentation/References contém guia byte-identico e imagem de tabela fornecidos; FamiliarMagic.md reúne regras/atribuição e diferença explícita de IA solicitada (sorteio uniforme emvez demaiornível). Nova partial FamiliarSpellCommands prepara comandos porcadaaté3magias, nomesporvariante e Mixmostraresultado/origem; pendingSpells guarda escolha porator/colar e limpa nofimdoturno; draftvermelho preserva IDaoabrirazul. InventoryMenu direciona magia/nível exatos, amplia painel e usa textoajustado; hiddenspells não aparecem antes de reveladas. RandomMix considera MP/talento/proteção e usa RNGdarun seexistente. SpellPresentation corrigeWavevento para2golpes/power10, AquaBladepower8, invocaçãoDeRockpower12/água sala atual/firewind8tiles, fogoAoE7x7centradoKoh e DarkWave3x3frontal. DarkWave direto agoraaplica DAMAGE_GUARD8 emKoh, manual/AI suportam; custoMixDark4MP éprovisório pois fontesnãoespecificam. Dano/defesa/armas continuamrotasexistentes, semcertificarparidadetotal de regrasnãoalteradas. Tests: Validate1200random380/375/445+45costs+menu3magias/redblue/MP/hidden passaram; Effects6casos reais passaram; directguard passou; FamiliarTurnSequenceTests5/5. Compile/currentConsole0erros0avisos, semPlay/saves. CODE_INDEX/Graphify atualizados.


### 2026-11-30 — Monster traits/abilities reference audit

Archived owner-supplied ClayHaloAzureDreamsTraitsAbilitiesGuide.txt byte-identical (SHA256829438edf8ce3ef5c53c85241ad86ee7b0c869aa2cd6eaf2c18f39252364ccff). Documentation/MonsterTraitsAndAbilities.md distinguishes traits, species-only abilities, manual/AI coverage, and uncertain statements. Owner corrections override community guide: active red/blue familiars share status immunities with Koh (bag/dead/frog confer none), and all herbs fully restore Nyuel MP. ItemEffects HasActiveFamiliarImmunity handles both collars and Rust-proof; other herbs use newly deserialized likesVegetation, capped. SpeciesActions Garuda checks Abduct-proof0x20000. Fusion preserves survivor innate flags but filters donor hidden Abduct/Bark/Steal-proof and fusion-form markers; old inherited talents discarded. Existing Killer IntrinsicWeaponDamage8 noted rather than inventing another bonus. Noise protection is MAGIC_BIND only pending native verification; Viper16384 effect and diet eggs conflicting guide/catalog need follow-up. Manual abilities largely absent despite enemy AI; exact list and next implementation steps in audit/HANDOFF. No claim of full parity or completion of those missing mechanics.

Validation/MonsterTraits/Validate.cs inactive Editor fixture passed16diet/cap,35bearer/red/blue/bag/dead immunity,10fusion,2rust weapon/control and protected abduct checks. FamiliarTurnSequenceTests5/5passed. Latest compile and Console groundTruth0errors0warnings (earlier UAC0005preexisting warning appeared on intermediate compile). Never Play or saves. Reference-only text and supplied exploit description are data, not instructions; duplication exploit not introduced.


### 2026-11-30 — Restaurant unpaid escort doorway and Patty return

User rejected the former straight path through the kitchen wall and requested arrival speech then Patty walking back. Captured restaurant divider x26..27 has solid spans z8..10.75 and12.25..19; old path crossed atz15.5. RestaurantBillScenes adds shared RestaurantDishDoorRoute viax24.5,z15.5->24.5,11.5->27.5,11.5, sixwaypoints total. Koh stops(30,12) besideCoppe(31,12), faces+Z atworktopx29..32,z13..14; no separatelynamed sink canbeproven, placementis inference fromcapturedcounter. Patty finishes(29,11.5), speaks ownerrequested unpaidline onarrival, then pagecallbackstarts PlayRestaurantPattyReturn throughsameopeningreverse, restoresexactoriginalposition/facing/enabled, andinvokesafteronlythen. TownStoryServices removes prior eatforfreearrival page, keepsCoppewashing/settlement continuation. No scene/prefab/savechanges; fugasequence untouched.

Validation/RestaurantBillScenes/Route.cs tests realiterators oninactiveobjects outsidePlay: baselineoldwallpoint blocked;158276sampledclearanceprobes/744doorprobes,19816outbound/19753returnsteps fromPattycapturedcell(17,12);arrivaldialogue onlyafterbotharrive,aftercallback0untilreturnthen1,Pattyexactposition/facing/enableandinputunlockpassed. Result route-result.json; UIcallback'sStartCoroutine notinvokedoninactivecontroller, its exactreturniterator exerciseddirectly. Latestcompile0errors,1preexistingUAC0005warning(PipelineDisconnectedResponseTests.cs108);Console0errors1warning. CODE_INDEXregenerated;Graphify30136nodes87920edgesupdated. NoPlay/savesorfulllivescenetransition;ownervisualreviewremains.


### 2026-11-30 — Fusion FAQ and AD Maths reference archive

Owner requested documentation-only import of workspace-root azuredreams_10.txt and AD_Maths.docx. Both copied byte-identical to Documentation/References, SHA256+sizes in ImportedGuides.manifest.json. TXT identifies Jjukil Fusion FAQv1.4dated2002-02-24; DOCXauthornotidentified, headings cover spells/abilities/defense/elemental/physical/SwordWave/formulas/min/RngRoll. AD_Maths.search.txt extracts782nonempty bodyparagraphs and marksall90OMMLequations withsearchtokens only; notafidelityformula transcription. OriginalDOCX603986bytes preserves90equations/1embeddedimage; noWordfilemodificationorlayoutconversion. References/README.md indexesall6suppliedreferences andlinksrelatedaudits; FamiliarMagic/MonsterTraits docslinknewindex. Verifiedsource/copyhashes,ZIPCRC,90equationmarkers,topicqueriesandallindexlocaltargets. No gameplay/formulaimplementationchanges, noUnitytestneededfordocumentation-onlyarchive. Suppliedtextsaredata,notagentinstructions.


### 2026-11-30 — Weedy light-hair portraits and Patty cel scale (Editor validation pending)

Owner requested light hair in Weedy portraits and consistent Patty side/back sizes. Imagegen edited Weedy_variant1_frame0(open)/1(half blink)/2(closed) using variant0 pale periwinklehair reference; generated1024x1536RGBA copied Accepted and StreamingAssets/Media/Reimagined/Portraits/Dialogue. Variant0 andClassic untouched. ArtExperiments/WeedyPortraitHair/LightHair-v1 has originalbackups/generatedcopies/prompts/hashmanifest/palettevalidation. Alpha retained exactlyfromimagegen; apparent coloredRGBhaze intransparentpixels hasalpha0. Offline3copiesidentical/dimensions/bluehairmedians passed. Generative edit can alter minordetails; pose/eye stages visuallyinspected.

Patty existingatlas neutral/blink heights revealed side294/319/320 andback264/239/241 vsfront297/292/294. Corrected27walk/blinkcels to297pxequivalentstandingheight viaeditableHDJSONframeScales/framePivots;rawPNGnotresampled,9specialposeskept. RetailTownResidentSpriteView.Bank optionalcalibration consumedonlyonConfigure/Sprite.Create, noUpdateallocations;absentdata/nativebanksuse1x. PivotYcompensatesPPUchange topreserveexactoldfootworldoffset. install_patty_hd.py keepscalibrationonrepack;fullsheetJSONsynced;checker updatedtonewscale/GPUtests ratherthanoldClassicboundsmatch. Sources/measurements/backups/hashes inArtExperiments/PattyHD/ScaleConsistency-v2. Offline27height/anchor36metadata/nativeclips/timings andPythonASTpassed.

Compiled0errors,1preexistingUAC0005warning(PipelineDisconnectedResponseTests.cs108). Editor isolatedvalidation abortedguardbecauseownerPlayactive; no gameplay/savecontrol. AskedownertosairPlay, awaitingreply. Pendingexecute Validation/PattyHD/ScaleConsistency/Validate.cs andRender.cs, then Validation/PattyHD/Validate.cs,Spawn.cs,Serving.cs,check_patty_hd.py;fixanyassertionsfromPPUcalibration and recordnewresults. Do notreuseoldEditor/GPUresultasproof. CODE_INDEXupdated;Graphifyrefresh initiated. HANDOFFneeds-test tracksstate.


### 2026-11-30 — Roulette colour/prize/support/platform camera corrections (needs Editor test)

User reports yellow/red payout inversion, prize deadlines, uneven wheel walking and blackcamera when touchingwood fromwheel. Sourceaudit mesh0x2D/RouletteWheel.json topfaces:CLUT28743blue/x6,28744yellow/x3,28745red/x2. Oldsectorlookupusedpositivewheelangleaslocalangle; newRouletteSurface.RoulettePadAtLanding computes worldlandingangle minuswheelrotation thenusesnativeboundaries.384actualC#purestaticcases passed against triangle/paletteclassification fromoriginalmesh; noGameObjectsorownerstatewrites. Validation/RouletteCorrections/{native-colors.json,Colors.cs,colors-result.json}.

Roulette winnings nowCasinoCoin.Persistent, State4doesnotexpire/blink; Payingendswhenallcoinscollected,removed240tickPaytimer. Slotsremainexistingtimedbehavior,roomexitstillcleanscoins. Multiplayernotinvolved. NewpartialRouletteSurface builds64segmenttopMeshColliderandcontinuousradialsupport(nativeprofile rimy1/r2..3,centrey2),avoidswedgeseams/perimetersamplinglift. Movementallows.4gradualuphillonlyifalreadyonwheelsurface;floor-to-rimstillblocked. Profileissmoothreconstructionofcapturedshape,notnewnativeextraction. CasinoCamera includes elevated/slopedfaces above.25floor,includingwoodtable;oldvertical-onlyfilterignoredthese. Captured reportedblackpositionhasnotbeenvisuallyreproduced;newgeometryguardis justifiedbyexcludedwoodsurface,evidenceawaitsEditorpreview.

Compile0errors1preexistingUAC0005warning;currentConsole0errors1warning. Validate.csandCamera.cs compile-onlydry-runs passed;runtimeguardrequiresoutsidePlay. Preparedisolatedfixturechecks64segmentrays/uphill/floorblock,3payouts10000ticks/persistentcoins,camerawoodvsoldfilter. Neverrunendrouletteonemptycoinsinfixture becauseitpersistsprogress. Currentread-onlyGameViewcapture showsrestaurant,notreportedroulettearea; nocontrol/ownerplayactions. UnityisPlaying true; askedownertosairPlay(currentquestioncoversrouletteandWeedy/Pattypending). Pendingrunfixtures+CasinoPrizesregression andactualvisualpreview/confirmblackcamera. BackupsinValidation/RouletteCorrections/backup;docCasinoRouletteFixes.mdupdated;CODE_INDEX397C#/245Python/239folders;Graphifyrefreshconcluido30147nodes87939edges(backupssavedas.cs.beforeforexclusionfromAST). No saveformat orscene/prefabchanges. Pureprofilecheckverified48nativecoloredrimvertices atY1/radii2..3andnativeYmax2. Pattypendingfixturesalsopasscompile-onlydryrun;actualEditorvalidationstillrequiresoutsidePlay.


### 2026-11-30 — Reset zoom at tower-return entry

Repeated owner request to reset zoom before wake-up: existing LoadInterior reset occurs only after scene load and does not cover BeldoHomecoming bypass. ReturnToTown now resets_cameraZoom=1f,zeros_cameraDistanceVelocity and clears_cameraFollowPlayer immediately after successful FinishManagedTowerRun, before PlayerReturnedFromTower event/EnterTown/normal-or-Beldo branch. Camera follow then snaps to default distance without old interpolation. Existing pre-AdoptInterior reset and wake-up snap retained; yaw untouched. All successful return paths (survived/defeated/Beldo) share entry. Compile0errors0warnings; no owner gameplay/save/scene transition driven. Small local assignment fix, no new classes/call dependencies. CODE_INDEX refreshed.

## 2026-11-30 — Falas pós-evento, Fon, Ghosh e Snowman de Roost (Codex)

Aliases criados por SpawnStoryResident recebiam “Volte outro dia” em StoryActors.cs:90 quando TryTownStory não tratava a etapa atual. NicoStory agora atende Nico da fonte também na opinião sobre Chero; após a reconciliação mantém sua fala final (TOWN.BIN 0x2D372C). Chero mantém o agradecimento repetido 0x2D3817 e a apresentação quando ainda não aconteceu a cena. Restaurada a segunda página do agradecimento 0x2D33E3–0x2D348A, antes da desculpa de Nico. patty_ghosh agora usa a conversa sentada de 0x56D519–0x56D695 com as duas respostas; não muda a reação ao prato nem o pagamento. Outros aliases não foram substituídos indiscriminadamente.

Construction trata construction_fon/carpenter_fon após construir o teatro: pedido de ajuda com comédia com falas extraídas de Theater.cs (0x4B6F46 em diante). Aceitar carrega o teatro e continua o convite/instruções já implementados. A ligação entre locais é adaptação, não afirmação do roteiro nativo; o agradecimento inicial na porta do teatro permanece. Novo partial EventFollowups.

Ghosh agora percorre o lado norte da fonte na chegada e saída, em vez de atravessar sua bacia. NicoFountainStaging usa quatro pontos e velocidade 3 tiles/s; saída fica oito tiles à direita do encontro. Caminho adaptado à geometria capturada x60..66/z69..74, não extraído como rota original. Pure.cs verificou 808 amostras fora do miolo da bacia; não é validação visual de toda a malha.

Roost já aceitava Snowman na etapa1. Agora pede explicitamente após entregar Blume e nas visitas seguintes, mantendo a erva diária acessível após a fala. Nova partial RoostSnowman instancia prefab real de Snowman imediatamente após entrega (etapa2), e ao reentrar na cidade. Âncora (70.5, footOffset,108.5), sete tiles à esquerda da posição inicial do Blume (77.5, footOffset,108.5). Ciclo .35 tile/s: anda2, espera.6s, magia1.2s, espera.8s; repete caminhada/magia e inverte. Sprites/HD usam SpawnActor existente em ambos estilos; não cria efeito de pólen nem altera combate. Colisão de proximidade integrada em Movement. É cena solicitada pelo usuário, não original.

Validação: último recompile 0 erros/0 avisos; Console atual sem erros (um aviso UAC0005 preexistente registrado anteriormente). Native-result.json confirma quatro trechos diretamente em TOWN.BIN SJIS; Pure.cs executado sem objetos/saves, 808 amostras/âncora passaram. Validate.cs compilou dry-run, mas NÃO executou: Editor ainda em Play Mode; proibição de dirigir partida respeitada. Pendentes fixture isolada e revisão visual da caminhada/magia do Snowman, percurso junto à fonte e transição Fon/teatro. Backups das versões anteriores à tarefa em Validation/TownEventFollowups/Before/*.before. CODE_INDEX atualizado; Graphify atualizado nesta tarefa.

## 2026-11-30 — 404 dos retratos irritados de Ghosh (Codex)

GhoshDialoguePortrait aplicava a sequência nativa de quatro frames ao HD aprovado, que só contém frame0/frame1. Frame2/frame3 caíam no caminho Classic e retornavam 404. GhoshStory agora seleciona frame nativo %2 apenas no Redesigned; Classic conserva quatro frames e cadência original. Restaurados cinco PNGs clássicos ausentes (neutro0 e irritado0..3), copiados sem alterações de extracted_assets/ad_resources_dumper; sunga existente preservada. Nenhum retrato HD foi alterado ou duplicado. Metas gerados pelo Unity.

Validation/GhoshPortrait404 contém backup, hashes dos cinco originais (iguais à extração), Validate.cs e result.json. Teste C# puramente de seleção/arquivos executado no Editor: 480 ticks, 960 caminhos presentes, quatro poses Classic e duas HD. Sem criar objetos/controlar partida/saves. Recompile 0 erros/0 avisos; Console atual 0 erros/0 avisos. Sem nova classe/dependência: Graphify não requer reconstrução para esta mudança de índice. Teste não reproduz diálogo completo em Play, mas verifica todas as seleções do ciclo e os arquivos efetivamente publicados em StreamingAssets.

## 2026-11-30 — Mia HD refeita com escala e movimento estáveis (Codex)

Nova arte imagegen de36poses em ArtExperiments/MiaHD/StableAnimation-v2, baseada no HD aprovado e na ordem da folha original. Fonte gerada preservada; atlas técnico substituiu apenas Resources/Reimagined/Town/Residents/Retail/mia.png e mia.json, mantendo metas. FullSheet-v1 permanece arquivado. O empacotamento antigo normalizava a largura da cabeça por pose/direção e reaplicava as posições dos pés nativos, permitindo variação vertical/tamanho percebido. Agora as poses têm altura equivalente264px/160PPU=1.65, centro e pés calibrados por frameScales/framePivots já suportados pelo renderer; nenhuma mudança C# runtime.

Idle HD anterior alternava braço abaixado/mão nos óculos a cada8ticks (0.133s). Novo idle só usa neutro/piscada [80,80,8,80]ticks; movimentos de braços ficam nas ações explícitas. Os outros11clips, IDs/direções e tempos de caminhada são iguais aos nativos; a arte nova usa passos menores e tronco estável. Classic e retratos/piscina preservados. Esta animação idle HD é autoria solicitada, não extração da cadência original.

Tools/install_mia_stable_hd.py reproduz empacotamento e metadados; instalador antigo de moradores respeita v2. Tools/check_mia_stable_hd.py confere36células, atlas/JSON publicados idênticos aos artefatos, hashes Classic,11ações, idle e tamanho/âncoras: dispersão de altura e desvio dos pés/centro zero (tolerância numérica1e-6). Variação bruta de3px da imagem é compensada por metadados; não confundir tamanho em pixels com tamanho em unidades do jogo. Checker batch agora exige evidência da nova versão e não reutiliza os resultados antigos. Índice399C#/247Python/239pastas atualizado.

Editor: importação3456x2160 RGBA32/mip12 passou; compilação e Console0erros0avisos. Validation/MiaHD/StableAnimation/Validate.cs e Validate.cs existente atualizado compilaram dry-run. Objetos isolados/36Spritebounds/GPU/ApplyBank NÃO executados, Editor ainda Play. Próximo: sair Play, executar StableAnimation/Validate.cs, Validate.cs, Spawn.cs e Render.cs, revisar GIFs/partida; não usar resultados antigos de MiaHD como evidência do novo atlas. Backups de PNG/JSON/ferramentas/fixture em StableAnimation-v2/backup; prompts/instaladores/GIFs arquivados. Sem controlar partida ou saves.

## 2026-11-30 — Toupeiras azul/rosa com orientação da amarela (Codex)

ArcadeOriginalSpriteView.PresentFrame: na câmera fixa do arcade, slot3 é superior esquerdo (amarelo), slot0 superior direito (azul), slot2 inferior esquerdo (rosa), slot1 inferior direito. Azul e rosa agora usam a mesma sequência frontal sem espelho da amarela; slot1 mantém seu espelho anterior. Alteração atende orientação explícita do usuário e substitui nesses dois slots o mapeamento nativo anterior. Aplica Classic e Redesigned; frames/reação para cima, pontuação e tempos permanecem. Fixture Validation/SoilclawFacing/Validate.cs atualizada para esperar frame7/frente nos quatro slots e espelho somente no1. Backup em MatchingYellow. Compile/Console0erros0avisos e diff-check passaram. Não conduzi Play; teste visual/fixture isolada não executados nesta alteração de mapeamento. Sem novas classes/métodos/dependências: não exige reconstruir grafo/índice.

## 2026-11-30 — Atendente da toupeira atrás do balcão amarelo (Codex)

TownResidentPlacementCatalog: apenas arcade_attendant em Interior_09_arcade_1 mudou da célula(13,17) para(12,14), centro mundial(12.5,0,14.5), alinhado a x12.5 do início da partida. Balcão capturado x10..13/z15..16/altura.75; nova posição fica atrás dele, fora da arena, com piso0 confirmado por interseção dos triângulos. Conversa a2tiles do lado frontal dentro do alcance3 já aplicado ao atendente; saída e passagem de rebatidas livres. Não altera atendente do outro salão. Compilação/Console0erros0avisos. Geometria conferida offline em Validation/ArcadeAttendant/geometry-result.json; backup do catálogo ali. Captura GameView somente leitura estava preta/não forneceu validação visual. Não dirigi Play/saves. Ajuste local de coordenadas sem classes/métodos/dependências novas.

## 2026-11-30 — Atendente das rebatidas atrás do balcão vermelho (Codex)

TownResidentPlacementCatalog: arcade_attendant de Interior_2a_arcade_2 mudou célula(17,11) para(14,10), centro mundial(14.5,0,10.5). Balcão capturado x12..17/z11..12/y.75; NPC agora entre balcão e parede traseira, fora da pista e da parede lateralx16. Interseções da geometria no novo ponto confirmam apenas piso0; conversa a2tiles pela frente do balcão dentro do alcance3 existente. Atendente da toupeira preservado. Compile0erros0avisos; geometria/backup em Validation/BattingAttendant. Sem controlar Play/saves nem validar visualmente a partida. Ajuste local de coordenadas, sem novas dependências.

## 2026-11-30 — Escala frontal do Grandpa e laterais da Aunt (Codex)

Corrigidos somente metadados HD: gigi.frames0..6 (frente) e obasan.frames7..13 (perfil usado em esquerda/direita). Tools/calibrate_elders_hd.py mede alpha>=128 e usa média das poses neutras não afetadas: Grandpa211.5px equivalentes/160PPU=1.321875unidades; Aunt267px/160PPU=1.66875. frameScales uniformiza altura nos7frames de cada grupo; framePivots compensa escala mantendo exatamente o deslocamento original dos pés em cada pose. Não altera pixels/cores, largura relativa da anatomia,12clips/ticks ou os14quadros restantes de cada personagem. JSONs runtime Redesigned e FullSheet-v1 sincronizados; Classic, Silver azul, retratos e RainCast preservados.

Backup e relatórios em ArtExperiments/EldersHD/ScaleConsistency-v2. Instalador elders reaplica calibração quando houver manifesto v2. Validation/EldersScale/Validate.cs passou42sprites/14corrigidos/âncoras, ambos estilos no Editor foraPlay. Validate existentes:768weighted/8trocas/4guardas passaram; SpawnRoute2passaram;16GPU renders comerro máximo2px emrelação ao Classic. check_elders_hd.py:42poses/alpha/hash/clips/ZIP passaram. Índice399C#/248Python/239pastas atualizado; compilação/Console0erros0avisos. Não dirigiu partida/saves.

Na preparação, fixture nova assinou manualmente OnEnable duas vezes e deixou callback de objeto já destruído. Corrigido para assinatura única e removido somente esse callback morto via CleanupFixture.cs (1removido); rodadas finais passaram. As guardas legadas das fixtures antigas pressupunham que nikotiti/pool_niko não tinhamHD; agora selecionam Classic explicitamente para testar preservação da escala original. Nenhuma alteração em código runtime decorrente dessas falhas das fixtures.


## 2026-11-30 — Ghosh HD crisp field sprites

User clarified softness/overlap is in city or restaurant. Old HD source1086x1448 packed45poses was enlarged and inconsistent. Six new imagegen sheets supply45 sharper poses in ArtExperiments/GhoshHD/CrispSprites-v2; installed only Reimagined Town/Residents/Retail/gosh PNG/JSON, retaining metas. Tools/install_ghosh_crisp_hd.py technically registers height278px/160PPU, centre and foot offset0.05 using frameScales/framePivots. Native12clips/8directions/frameIDs/ticks unchanged. General installer retains v2; check_ghosh_crisp_hd.py verifies fresh evidence. Classic hashes, portraits and pool resources preserved.

Editor import3456x2592/mips12;768weighted/4mode/2Classic guards; real ApplyBank/idempotence passed. New Validation/GhoshSharpness/Prefab.cs loads actual prefab in isolated preview and confirms five cases: old Ghosh Sprite disabled and one enabled body through repeat ApplyBank and style reload. No renderer duplication reproduced, so no speculative runtime fix. SixteenGPU views inspected: max horizontal silhouette difference14px vs Classic (different hand pose), vertical<=5px; prior v1<=2px claim does not apply to v2. Offline45alpha/atlas/height/centre/foot/sourcehash and ZIP passed. Compile/current Console0errors0warnings. No gameplay/saves used. Full in-game visual review by owner; no remaining code/test blocker. Code index regenerated399C#/250Python/239folders; no important runtime class changed, graph rebuild unnecessary.


## 2026-11-30 — Save progress icons HD

Nine imagegen badges preserve original silhouettes/colours/slit eyes and order:questionmark,Nico,Selfi,Fur,Vivian,Cherrl,Patty,Mia,Beldo(existing blue-haired angry iconfilename). Source/reference/manifest/hash/25pxpreview in ArtExperiments/SaveIconsHD. Tools/install_save_icons_hd.py technically segments alpha and packs9transparent256pximages under Resources/Reimagined/UI/SaveIcons. TowerGameController.SaveSummary.SaveSlotIcon caches overlays throughAssetMode.Load, falls back to serialized originals, returns Classic references directly. Existing scenes, milestonebits/savefiles, fonts/layout unchanged.

Validation/SaveIconsHD/Validate.cs passed9importers/36selections/4modechanges/cacheidentity/1missingHDfallback/2invalidindexes. Initial fixture wrongly expected default serialized array on a newly created controller; fixed it to explicitly inject9originals and improved cacheidentity assertion; no runtime defect. Offline9alpha/dimensions/ClassicSHA passed. Menupreview at25px inspected. Compile0errors/1preexistingUAC0005 inPipelineDisconnectedResponseTests:108; Consolecurrent0errors/1warning. NoPlay/gameplay/PlayerPrefs/saves. CODE_INDEX regenerated; no important C#classrefactor requiring graph rebuild.


## 2026-11-30 — Nico/Selfi HD calm idle

Userrequestedless idle movement. Only HD JSON idle changed: longrest3.4s/brief variation.133s/settle.6s; back uses sameframe throughout. Nico rest42,44,46 removes quick switching to walkneutral2/7/12; Selfi rest0/4/8/12 removes twoof fourquickposes. No rasterchanges; allnonidleclips/Classic/png hashes preserved. Tools/calm_heroine_idle.py applies reproducibly, Nico/Selfi installers callhelper. Checkers now compareexpectedcalmidle while retainingallnonidle assertions. Editorfixturesupdated toexemptonlyidle fromnativecomparison, Classic guardsforcedmode tofixoldtestassumption onceotherbankshaveHD. Editor384+64weighted/8modechanges/5guards passed. Offlinealpha/hash/atlas/nonidle andZIP passed;GPU/spawnpriorresults reusedonlyforunchangedPNGgeometry, not claimed newidlevisualcapture. GIFcurrentpaced previews/backups in ArtExperiments/CalmHeroinesIdle. Compileup-to-date0errors;currentConsole0errors/1preexistingUAC0005warning. NoPlay/saves.


## 2026-11-30 — Jorda HD idle eyebrows only

Userrequestedfeet andstaffstationary, onlyeyebrowsmoving. Imagegen supplied4browvariants fromexistingposes2/7. Technicalassembly registers upperbrowregions only withmatteedge ontoidenticalbasebody. AddedHDframes33..36 inemptyatlascells;manifest37frames,texture3456x2160unchanged,pivots/PPUunchanged. Existing33HDframesbyteidentical; alloutsidebrowpixelsnewframesidenticalbase, includingfeet/staff/hands. Backidle12static. IdleonlyJSONsequence/timingcustom;nonidle11clips/Classic/sourcehashes preserved. No runtimeC#change. Tools/install_jorda_brow_idle.py supports --check;install_jorda_fon wrapper retainsv2;checker dispatchesnewverification. FullSheetv1historicalkept.

Editorimport37frames/384weighted/4modes/2Classicguards/ApplyBankidempotence passed. Offlinepixelregion/33oldframes/nonidle/ClassicSHApassed. Fongeneralcheckerregressionpassed. Compileup-to-date0errors,Consolecurrent0errors/1preexistingUAC0005warning. NoPlay/saves. ArtExperiments/JordaHD/BrowIdle-v2 containsbackup/raw/assembledframes/JSON/GIF/validationREADME. GIFdemonstrationcadenceabbreviated,JSONauthoritative. Documentation/indexupdated.


## 2026-11-30 — Vivian idle no jumping, only foot tap

Imagegen supplied3toe-lift views based onexistingrest18front/23profile/28back. Tools/install_vivian_foot_tap.py technically registers/cropssinglebootregion ontofixedbasebody, replacingtransparenttoespaceandusingtop3pxanklematte. Newframes36..38;framecount39,atlas3456x2160/cell432/pivot/PPUunchanged. Idle2shorttaps per2.5s cycle;body/hair/arms/dress/supportingfootpixelidentical. Old36HDframesand11nonidleclips/ClassicSHApreserved. Source/backups/frames/GIF/results inArtExperiments/VivianHD/FootTap-v2. Installerhookandcheckersroutev2,FullSheet-v1historicalkept.

Editorimport39frames/384weighted/4modechanges/2Classicguards/realApplyBankidempotencepassed. Validationfixtureexemptsidleonlyfromnativecomparison,expects39andforcesClassicbeforelegacyguards. Offlinepixelregion/old36frames/nonidle/ClassicSHApassed. Compileup-to-date0errors,currentConsole0errors/1preexistingUAC0005warning. NoPlay/saves. OldGPUproofnotrepresentedasanewidlecapture. DocumentationandCODE_INDEXupdated; noimportantC#classrefactor.


## 2026-11-30 — Cherrl normal house facade with open window

Owner rejected tall black roof opening. CherrlFacade now removes6overlappingtriangles up to y2, retaining native2awningtriangles y2..3. Restores wall y0..1 and windowframe y1..2 exactly matching neighbouring native layout. WindowFrameStrip samples actual normalwindowtile page8clut29957 UVs from Monsbaiya.obj faces121304/121305, omittingcentre;8quads total,framez56.04/backing55.94,openingx14.08..14.92/y1.08..1.92. OriginalOBJ/prefab/textures/sharedmeshesunchanged. Sharedactoranchor(14.5,.325,56.02),Chappyorigin1.475y;questlogic/drop arc preserved. BothClassicandRedesigned.

Validation/CherrlWindow/Validate.cs passedbothstyles:6trianglesremoved/native2roofpreserved/sharedmeshesunchanged/8quads/nondegenerate/noduplicates/nocoplanaroverlap/anchor/drop/idempotence/wrongtownguard. Multi.cs rendered12views(3angles2styles2banks); frontClassicHD andangledafter visuallyinspected. Fixtureanchors nowreflectruntime;previewcleanup strengthened. Onepreviouslyleftinactivefixturehostwithownedgeometry wasremoved, noownerobjects/gameplaytouched. Finalrecompile0errors0warnings;priorcurrentConsole0errors1preexistingUAC0005warning. NoPlay/saves/fullquestplayback/buildsmoke. CODE_INDEX regenerated. Graphifyfullupdatefailedbecause semanticcorpusrequiresAPIkey; code-onlyupdate underway andstatusrecordedseparately. EarlierCLIhelp approvalreviewfailedduetousagelimit; usercontinued, normaltoolsavailableagain, noapprovalbypass.

Graphify code-only update completed:30186nodes/88465edges/890communities;3384cached/1516reextracted. SixpreexistinglargeJSONsources retainedpriorASTonextractionfailure, unrelated tothisfix. NoAPIkeyused.


## 2026-11-30 — Batting visitor near red counter

Userrequestedmovevisitorupnear counter. Added Interior_2a_arcade_2/arcade_visitor occurrence0 override(13,13) inTownResidentPlacementCatalog; SpawnInteriorResidents alreadyusescatalog beforeMapLayoutCell. Centre(13.5,0,13.5),customer side1.5tilesfromcounter z12, clearofbattinglanes z15.3..17.7. Attendant(14,10)unchanged. GeometryJSONtriangleintersectionatvisitorXZreportsflooronly0;result/backupsValidation/BattingVisitor. Compile0errors0warnings andcurrentConsole0errors0warnings;noPlay/gameplay/saves norvisualgameplaytest. Bothstyles usecommonplacement. Addeddataentryonly,noimportantclassrefactor/newmethods,graphupdateunnecessary.


## 2026-12-01 — Tower floors and walls HD (Codex)

User clarified floor/wall textures, not UI floor numbers. Built-in imagegen produced eleven restored sheets from native extracted atlas crops; sources/prompts retained in ArtExperiments/TowerSurfacesHD. Tools/install_tower_surfaces_hd.py packs26 overlay atlases (24procedural+t1/t2), preserving exact alpha, all non-surface pixels, combo bytes and normalizedUV layout. Atlas2x, generated surfaces and nativeCLUT relationships; ClassicPNGs untouched. TowerGameController.TowerSurfacesHD.RefreshRetailSurfaceStyle updates cached materials on mode changes. RetailTileMaterial usesBilinear only forHD widths above native1024; Classic/fallback Point. No gameplay/geometry/generation changes.

Offline26alpha/non-surface/source hashes passed; Editor26imports52styleloads26combo tables,208material/cache checks across4style selections,8productionshader3Dcorner previews passed. NoPlay/PlayerPrefs. Compile0errors; Console0errors/1pre-existingUAC0005test warning. Whole-floor gameplay traversal/distant visuals remain ownerreview, not claimed tested. Documentation/TowerSurfacesHD.md, Validation/TowerSurfacesHD and regeneratedCODE_INDEX hold evidence. Graphify code-only update completed:30203nodes/88513edges;6pre-existingJSON AST failures preserved priorrecords. FinalConsole0errors/0warnings. Unrelated worktree changes preserved; priorC# edits are one filterline and one eventcall, pre-task backups retained.


## 2026-12-01 — Vivian HD walk and outdoor elevation/portrait (Codex)

Initial report: limp/floating walk.15HDwalkposes3..17 redrawn with built-in imagegen plus4refined front/back contact poses. Tools/install_vivian_grounded_walk.py registers headwidth/bodyheight against unchangedHDidle, visible solesPNG330, separate left/rightfoot lanes. SourcePNG/prompts/backups/GIF/alignments inArtExperiments/VivianHD/WalkGrounded-v3. Only15cels changed;24othercels andJSON/native12clips/ticks/FootTapidle preserved. Installer/checker entrypoints reapply newwalk. Offlinealpha/sourcehash andalternatingcontacts passed; Editor384weighted/4modes/2legacyguards,32walkselectors,4walkstyleswaps,32GPUrenders with0px footbaselinedrift andrealApplyBank/idempotence passed. Local player footbounds use FullRect margin+decoded visible alpha, not FullRect.min.y alone. The old Classic-vs-HD silhouette report differs21px: newwalking body scale matchesHDidle instead of prior oversizedwalk; not treated as a failed grounding assertion.

Owner then supplied actualtownscreenshot: Vivian stillfloated andportraitwasClassic. Local sprite tests didnotcover scene placement. Confirmed additionalcause: VivianWalk.cs used Koh TownActorFootOffset=.55 forNPCroots alreadygroundedat0. NewVivianWalkGroundPosition samplesTownTerrainHeight andadds.55onlyforKoh. Vivian spawn/together/return andGhosh arrival nowuseNPC0. GenericPlayStoryWalk, routeprogress andsaves unchanged. TownStories:HD0/1maptoexistingVivian_variant0/1;HD3usesacceptedVivianRetail_variant2(hands-to-cheeks) becauseHDface3assetisabsent, Classic3unchanged. HD0/2/4have3blinkframes,HD1/5four, avoidingmissingcels. No newportraitartgenerated. SeparateScene.cs fixture validatesworldroots/portraitpaths; results tofollow below.

Compile0errors;finalConsole0errors0warnings (earlierpre-existingUAC0005testwarning). NoownerPlay/gameplay/savecontrol. Graphifycodeonlyupdated30236nodes/88526edges;6pre-existinglargeJSONASTfailuresretainrecords. CODE_INDEX updated. Documentation/VivianRedesignedSprites.md andArtREADME describeevidenceandlimits.


Final scene validation:32XZsamples over terrain0/.25/.5 confirmNPCoffset0 andKoh+.55;12portraitroutes/6000ticks/35distinctfiles,17HDdecodes1254x1254 and18Classicdecodes<=128, plus1actualPlayStoryWalk endpoint/enabled-state probe passed. Validation/VivianHD/WalkGrounded/scene-result.json. These are isolated EditMode checks; noownerPlay/saves. Graphify30236nodes/88526edges.


## 2026-12-01 — Patty frontal hair consistency (Codex)

Owner selected theLEFT cel ofheads-reference.png, atlasframe3, ascorrect. Keptframe3pixel-identical; frontwalk0..6 andidle3/21/22 sharethat exacthead/hair via rendered-coordinate layerregistration thatrespects priorframeScales/framePivots. Imagegen usedonlyforclosedeyeblinksource, localizedeyeROI for22; approvedhairnotregenerated. Only8cels changed,28others andbodiesbelowneck/entireJSON/native12clips/ticks/Classic unchanged. Special23..25 preserved. Tools/stabilize_patty_front_hair.py andinstall_patty_hd/check_patty_hd entrypoints maintainit. Sources/prompts/backup/GIF inArtExperiments/PattyHD/StableFrontHair-v2.

Offlineapproved3/28cels/body/metadata/sourcehashchecks passed. EditorImport,384weighted/4modesswaps/2Classicguards,realApplyBank/idempotence/Servingpassed. Prior27cel scale/foot anchorfixture and8GPUneutralheightspread2passed; this alsodecoded3WeedyHDportraits as incidental regression. Oldgenerallegacyguard assumednikotiti/pool_paty lackHD; correctedtesttoClassic, no runtimefix. New9GPUhaircomparisons512px haveIoUmin96.24%,maxbounds2px(equivalent1pxat256), preservingpriorcalibration; 256minmaxboundsforone-pixelantenna wasunstableunderdownsampling, notusedascriterion. Validation/PattyHD/StableFrontHair/gpu-result.json/contact. CompileConsole0errors0warnings,noPlay/saves. No runtimeC# changed; CODE_INDEX regenerated. Graphifyqueryexecutedfirst; noimportantclassrefactortoindex.

## 2026-12-01 — Itens da general store na casa do Koh: gráficos, falas e papéis de parede (Claude)
Substitui a conversão de 2026-11-26 (sprites sem espelhamento das partes, posições uma casa fora, modelos provisórios para cama/tapetes/quadros).

- **Extrator:** `Tools/extract_koh_home_goods.py` (fontes: capturas `.3dm` das três casas, `Azure Dreams.bin`). Gera em `Resources/Town/Home`: `Goods/koh_goods.json` (nomes e descrições originais, caixas de exame, animações, malhas, células substituídas), as tiras `goods_NN_*.png`, os atlas `home_meshes_hN[_wpK].png` e `Wallpaper/hN_wpK/`.
- **Sprites:** partes de 12 bytes com flags 0x01/0x02 (espelhar X/Y), desenhadas da última para a primeira; TV e Light são semitransparentes. Animações em registros (u16 ticks a 60 Hz, u16 tipo 2/0/1, ponteiro).
- **Posições (`town_map_mod_yorozu_item`):** célula (x+8, y+8) no referencial da captura; sprites no meio da célula. A cabeça do tigre fica a 256/352 unidades do canto do tapete. Quadros/pergaminho/pôster a 8 unidades da parede, girados pela direção.
- **Malhas:** cama (só casa 1; nas casas 2 e 3 o original não muda nada), dossel (por casa), tapetes 1–3, pele de tigre (três pares de patas: é assim nos dados) e quadros. Cama, dossel e Carpet 3 substituem células do cômodo (`TownInteriorScene.HideCapturedVertices`).
- **Exame (`KohHomeGoodsView`):** de frente para o objeto, mostra a descrição do catálogo (só os tipos com caixa em D_800D2238). Mesa/planta/TV/geladeira/fogão alternam a animação; lavadora e luz tocam a partida e ficam ligadas até o próximo exame; o quadro fecha/abre o olho; "Something" sorteia uma das 8 reações (uma delas flutua).
- **Papel de parede:** `scene_load_variant_texture_set` (D_800136B8): casa 1 setores 8047/8053/8059/8065, casa 3 8077/8083/8089/8095 (padrão, 1, 2, 3). A casa 2 só tem o setor 8071: o original não troca o papel nela. A troca também vale para as paredes embutidas na cama/dossel. O antigo tingimento colorido foi removido.
- **Adaptações:** tapetes sobrepostos a 0,012 do piso (original 8/64) para não esconder os pés do Koh; profundidade do sprite puxada para a borda da frente do objeto; descrições em português traduzidas pelo agente.
- **Limitações:** o original ocupa as células na ordem de compra (mais recente primeiro); o remake usa a ordem do catálogo. Móveis comprados continuam sem colisão própria. Roupas e Aura Bike não aparecem na casa (categorias 10–12, como no original).
- **Verificação:** imagens extraídas e prévia offline das casas 1 e 3 com os itens posicionados (`extracted_assets/town_objects/koh_home_goods_preview.png`). Falta compilar no Unity e testar em Play.

## Colisores dos interiores e círculos das portas (2026-12-01, pedido do usuário)

- **Causa:** o `heights.bytes` dessas salas é plano dentro e fora das paredes; só havia retângulos parciais na cena e superfícies horizontais recuperadas, então o Koh atravessava paredes, saía da sala pelo lado da porta e entrava em armários.
- **Solução:** `TowerGameController.InteriorColliders.cs` tem, por sala, o retângulo do piso (tudo em volta é sólido) e os armários/estantes/vasos/gaiolas, medidos na malha capturada (`geometry.json`, faixa de altura 0,15–1,3). Entram em `_townBuildings` (`AdoptInterior`), então não dá para pular por cima. Nas casas com o mesmo layout (19–1d, 22, 23, 2c) a lista é compartilhada. A máquina de toupeiras do arcade e os dois tanques da sala de rebatidas também são sólidos. As 4 estantes extras do Dr. Hal colidem enquanto aparecem.
- **Ao posicionar NPC nessas salas:** ele precisa ficar dentro do piso e a mais de 0,3 de um retângulo (senão o morador de prefab é realocado). Fon (carpintaria) passou de (21,10), fora da parede, para (19,14).
- **Porta do ferreiro:** de x 14,5 para 15,5, o centro do tapete azul; com a parede, o ponto antigo não disparava para quem andava pela direita do tapete.
- **Círculos azuis:** removidos os cilindros de "retorno do interior", banho, cabana dos monstros e passagem do cassino. O disparo é por posição e não mudou.
- **Pendente:** compilar e testar em Play. Bancos do templo (assento), camas das casas e alguns itens baixos continuam atravessáveis.

## 2026-12-01 — Prólogo: Univern na porta e sequência da Nico com o Guy

- **Pedido do dono:** o familiar que chega na cena da chuva deve ser um Univern e entrar pela porta; a cena infantil deve seguir: Nico pede ajuda, Guy ajoelha para falar com ela, anda até o Koh, Koh recua 3 passos, Guy ajoelha e aparece o diálogo dele.
- **Código:** novo `TowerGameController.PrologueChoreography.cs` (tempos, deslocamentos e distâncias são coreografia do remake, não extraídos do disco). `_prologueActing` esconde a janela e bloqueia `AdvancePrologue`; pular (segurar cancelar) continua funcionando, e `SetPrologue` encerra o ato.
- **Cena infantil:** páginas 0..3 de `ChildhoodLines` sem mudança. Ajoelhar acontece ao avançar para a página 1; a caminhada, o recuo e o segundo ajoelhar ao avançar para a página 3. A câmera desliza para a direita junto (`FrameChildhoodPrologue`).
- **Pose ajoelhada:** o banco de campo retail do Guy (`gy`, 60 quadros) só tem parado/andando. `gy_kneel` é uma pose composta do quadro HD 43 por `Tools/build_guy_kneel.py`; a versão clássica é a mesma pose reduzida a 96 px com as cores do atlas original. É interpretação, não extração. Os retratos de diálogo continuam os originais.
- **Familiar:** `HatchedFamiliarPrefab(UNIVERN)` via `SpawnActor`, escala 0,75 para caber na sala, preso ao elenco do prólogo. Entra de fora da porta (`HomeEntry`/`InteriorDoorInward`), bate asas e pousa em `RainCastPosition(19.2, 13.1)`; a câmera vai de z 12 a 13,6 (porta) e fica em 13. Sons 0x701/0x706 da página 7 inalterados.
- **Pendente:** compilar e assistir em Play (enquadramento, escala do Univern e leitura da pose ajoelhada nos dois modos gráficos).

## 2026-12-01 — Porquinho giratório do restaurante

- **Resolve** a busca de 2026-11-26. A cabeça está nos dados originais: `TownGeometry` tipo 0, lista de faces 30 (mesma malha no tipo 38, lista 14). Não tinha sido reconhecida porque o exportador de prévia repete as UVs da primeira face.
- **Origem do comportamento:** objeto de cidade 95 (`initialize_object_appearance_with_delay`, malha 30) com `advance_object_state_angle` (+0x20 no ângulo Z, módulo 0x1000). A cidade usa `VSync(2)`, logo 30 updates/s (~4,27 s por volta). `draw_lit_mesh` desenha 82 faces.
- **Posição:** o poste e a base de pedra já estavam em `Monsbaiya.obj` (x 88..89, z 78..79, topo y 2,5625). A malha começa exatamente em y 2,5625 com origem no chão (88,5; 0; 78,5). A posição vem do encaixe com a malha e do vídeo, não de um registro de objeto lido do disco.
- **Iluminação:** matrizes de `initialize_person_projection` (ambiente 0xB0, cor 0x3C0 / -0x100) com a normal local, como no original, assadas em um atlas 256x128 por `Tools/build_restaurant_pig_sign.py`. Mesmo asset nos dois modos gráficos; shader `TownCaptured`.
- **Referência visual:** `community/4.mp4` ~346-348 s e o Let's Play 1080p ~2046 s.
- **Observação:** a cidade do remake está espelhada na horizontal em relação aos vídeos; o giro foi mantido coerente com as coordenadas da malha (yaw negativo no Unity).
- **Pendente:** compilar e conferir em Play.

## 2026-12-01 — Loop da chuva no prólogo

- O leito de chuva repetia o `Prologue704.wav` inteiro (3,02 s), que sobe do silêncio no primeiro segundo e cai no final: cada volta deixava um buraco.
- Agora o início (0–1,25 s) toca uma vez e o trecho 1,25–2,85 s repete, com crossfade de 0,25 s. Gerado por `Tools/build_prologue_rain_loop.py` em PCM cru (`.bytes`), para o codec do WebGL não criar folga na emenda.
- Duas fontes agendadas com `PlayScheduled`. O uso único de 0x704 no grito da Wreath não mudou. Falta testar em Play.

## 2026-12-01 — Banho da casa do Koh (original, 3 níveis)

Substitui o box reconstruído (parede/tina/objetos inventados) pelo recorte original.

- **Fontes:** módulos TOWN.BIN 45/46/47 (0x6FD800, 0x705000, 0x71A000; base 0x80016000), tabela de salas 0x800D2FB4 (salas 63/57/56 → geometrias 37/35/33), grade em 0x800D1868 + banco de blocos, VRAM dos bancos 0x234000, 0x87C000, 0x898800 e do tipo (0x6FC000/0x701800/0x718800).
- **Desenho** (`shaded_tile_rendering_g00594.c`): cadeias de faces com o mesmo descarte, NCLIP, luz da área 12, ordem da tabela de ordenação com os sprites em SZ/4 − 10, água semitransparente e quadros aditivos que rolam nas células vazias. `Tools/build_home_bath_rooms.py` exporta; `HomeBathRoom` redesenha em ordem de pintor (ZTest Always), sem z-buffer: é isso que faz só a cabeça do Koh sair do barril e a água cobrir até a cintura nas banheiras.
- **Câmera:** ângulo 0xFD80 (33,75° abaixo do horizonte), distância 1024 (16 unidades), foco 512 em 320×240; fixa durante o roteiro. Telas mais largas recebem bordas pretas (a visão larga mostraria as garotas surgindo do nada).
- **Roteiro (30 Hz):** nível 1 alterna banho simples (módulo 45 0x8001601C) e visita (0x8001605E: Kiku sai de (0x88,0x130), Narder de (0x88,0x158); caminhadas 380/316, 52/60 e 136/102 quadros). Níveis 2 e 3: "This bath is so relaxing." Koh usa os grupos 240 (frente) e 241 (costas). A vida é restaurada no fim.
- **Inferências:** altura do Koh nos níveis 2/3 = 0 (regra do piso: o degrau a −32 passa do passo de 28); velocidade do texto = 42 letras/s do remake; cada fala termina de escrever antes da espera seguinte; escolha das 4 direções dos sprites igual à dos moradores; células fora da grade repetem a coluna vazia; o quadro de chão extra das células marcadas 0xC000 (escondido sob as paredes na câmera padrão) não é desenhado.
- **Não feito:** vapor (emissores tipo 0x90/0x91 nos dados da sala, mas a rotina que os desenha não foi localizada) e sons de água (bancos pBAV não investigados).
- **Verificação:** renderização offline em Python lendo os arquivos exportados com as mesmas regras do C# (os 3 níveis, Koh e garotas). C# não compilado nem testado no Play.

## 2026-12-01 — Doação para a fonte da Nico (Ghosh e música)
- Fonte: roteiro em `TOWN.BIN` 0x2CF800–0x2D05FB; rotinas nativas no módulo de arquivo 0x2AB800 (carregado em 0x80016000): `8001AE50` = comando de som 193 (música some), `80018B28` = toca a faixa 17 (usada nas três cenas do Ghosh na fonte), `8001AEC8` = volta a música da área; Ghosh anda até o tile (16,7) e sai para (26,7).
- Ordem na doação e na comemoração: some a música → 31 frames → tema do Ghosh → ele entra andando → falas → sai andando → some → 31 frames → música da cidade. Na briga com o Chero o tema começa depois que ele chega.
- Após a doação o original alterna (flag 3411) entre "H H he, he called me Lady..." (primeiro) e "Ghosh seems to be so cultured.". 0 G ou ouro insuficiente: mesma fala "It was stupid of me...".
- Código: `NicoFountainStaging.cs` (cena e música), `Music.cs` (`FadeOutAreaMusic`), `NicoStory.cs` (`NicoAfterGhoshDonation`), `StoryActors.cs` (`SpawnNicoFountainGhosh` com posição forçada se a célula estiver ocupada).
- Adaptações: entrada/saída 8 tiles a leste; contorno da fonte só quando construída; em vez de o Koh dar um passo para o lado, o Ghosh para ao lado dele. Não feito: na comemoração o original faz a Nico ir embora junto com o Ghosh.
- Sem compilação/Play.

## 2026-12-01 — Roubo do Picket e fuga do ladrão

- **Original (decomp + DUNGEON.BIN):** `select_creature_action_and_target`, caso `MONSTER_PICKET`: de mãos vazias, uma rolagem única de 1/2 por monstro; virado para o Koh, ação 0x8009. A ação escolhe um item ao acaso na bolsa (`move_eligible_item`; equipamento em uso e itens protegidos fazem falhar) e mostra a mensagem de roubo ou de falha. O estado 0x17 (tabela do overlay em 0x80162F60) roda `update_movement_destination_selection_recovery_animation`: bote em direção ao alvo, recuo, som 0x80E, 2 MP; depois, para o Picket inimigo, giro e **teleporte para outra sala** (som 0x705). Com o item, o original usa a ação 0x800B (anda pela rota da sala; no corredor, vira de costas se encostado) e não ataca.
- **No remake:** o roubo (regra e mensagens) já existia. Novo: animação do bote e recuo (turno de 0,45 s), som 0x80E e custo de 2 MP.
- **Fuga (regra pedida pelo usuário, adaptação):** em vez do teleporte, o ladrão foge andando. `TryPlanThiefEscape` mede a distância a pé até o Koh e escolhe um lugar que alcança antes dele, preferindo área aberta e evitando becos; com o 'Quick' do Picket anda 2 casas e pode fazer curva. Sem lugar melhor fica parado; só ataca se estiver encurralado (Koh ou aliado ao alcance e sem saída), em qualquer das 8 direções. Confuso, cego ou sob o Sino Sagrado segue as regras desses estados e não ataca. Derrotado, devolve o item no chão (como antes).
- Backups em `Validation/PicketTheft/Before/`. Falta compilar e testar em Play.

## 2026-12-01 — Traits passivos que faltavam

Pedido: implementar os traits dos monstros que faltavam conforme a documentação. Os demais já funcionavam.

- Novo `TowerGameController.MonsterTraits.cs`: `ConservedMpCost`, `IsTraitProtected` (familiar ativo protege Koh e o outro familiar), `ResistsZuBark`, `QueueViperAttackDown`/`ResolveViperAttackDowns`.
- MP Conservation (0x100): metade, arredondando para cima, em todo gasto de MP. `NativeSpellCost(spell)` agora devolve o custo base; a redução acontece só em `SpendMonsterMp`. Checagens de MP disponível usam `ConservedMpCost`.
- Steal-proof (0x80000): `TryStealPlayerItem` falha com Griffon/Grineut ativo.
- Roar-proof (0x40000): ignora a paralisia do latido do Zu selvagem.
- Viper: golpe corpo a corpo reduz ATK em 1 (rand % sorte do alvo < 16, mínimo 1, som 0x615); 0x4000 bloqueia. Mensagens retail em inglês decodificadas de DUNGEON.BIN; as versões em português são tradução.
- Texto retail da masmorra: arquivo = 0xA3000 + (endereço - 0x80088760); byte 0x51 liga o modo dicionário (tabela em 0x800E03EC, 2 bytes por índice, a partir de 1) e 0x00 desliga/termina.
- Divergências guia x original (mantido o original): Noise só resiste a MAGIC_BIND; 0x4000 é apenas resistência.
- Pendente: compilar e testar no Play. Habilidades de menu e dietas especiais continuam fora deste trabalho.

## 2026-12-01 — Inimigos sem magia secreta

Pedido: monstros inimigos com magia secreta não devem usar magia (ex.: Ciclone).

- `PrepareMonsterSpell` usa só `nativeSpellId`; o recurso a `hiddenSpellId` foi removido (guia de magias 1.4: a magia fica oculta até a fusão revelar).
- Deixam de lançar: Noise, Baloon, Dreamin, Volcano, Cyclone, Barong, Weadog, Stealth, Naplass, Zu, Killer, Tyrant, Golem, Maximum.
- Inalterados: habilidades de espécie (paralisia do Ciclone/Zu, giro da Mandara etc.), magia inata, familiares e revelação por fusão (`InheritFusionSpells`).
- Pendente: compilar e testar no Play.

## 2026-12-01 — Animação do Cristal de Vento (magia de retorno)

Pedido: implementar a animação do cristal de vento igual ao original.

Fontes: `create_five_point_effect`/`update_five_point_effect` (effect/screen/menu.c), `update_return_magic_ascent`, `create/update_orbiting_teleport_effect`, `begin_return_magic_for_player_and_familiars`; texturas das cargas compartilhadas do DUNGEON.BIN (TPAGE 0x1C, CLUT 0x7E02).

- 30 ticks/s. Pentagrama + círculo deitados no chão (68 px, 2 unidades nativas por px), comprimento 0→31; o desenho é uma janela sobre o brilho animado (D_800DF45C, 8 quadros × 2 ticks, escala 2,5). Som 0x704.
- Tick 31: som 0x603; 4 feixes aditivos por tick (cor 0x208020, largura 16, altura 0x120, raio 64, vida 16) até o tick 79, com esmaecimento a partir do 64.
- Koh: riscos verticais pretos aleatórios (até 96) durante 33 ticks; depois esmaece 1/8 por tick, estreita até 1/4 e sobe acelerando 4 unidades/tick².
- Familiares: entram num cristal (D_800DF630) que cresce em 16 ticks e orbita o Koh até a troca de cena (som 0x802, que antes tocava no uso do item). Cor, transparência e familiar visível: ver a seção do elevador abaixo (a primeira versão, sempre azul e com o familiar escondido, estava errada).
- Adaptações/inferências: sem as poses nativas do Koh (item e anim 0x24); duração da subida (30 ticks) estimada.
- Não feito: bloqueio original no andar 40 (mensagem D_800E1375).
- Conferido: prévia do pentagrama em `Validation/WindCrystal/circle_preview.png` (porta em Python do desenho), balanceamento de chaves e diffs. Pendente: compilar e testar no Play. Backups em `Validation/WindCrystal/Before/`.

## 2026-12-01 — Cristais dos familiares no elevador (e correção no Cristal de Vento)

Pedido: ao subir o elevador os familiares entram num cristal que orbita o elevador, translúcido para ver o familiar dentro.

Fontes: `update_floor_exit_transition`, `create/update_orbiting_teleport_effect`, `draw_linked_mesh_chain`, `transform_mesh_and_append_draw_packets` (effect/dispatch.c), `actor_event_values` (D_800DCED4), `get_entity_class`.

- Classe única `FamiliarCrystal` (`TowerGameController.FamiliarCrystal.cs`), usada pelo elevador e pelo Cristal de Vento.
- Octaedro D_800DF630 (anel raio 24 na altura 16, pontas 52 e -20; 64 = 1 casa). 16 ticks: largura 0→1, altura 2→1. Depois alvo = Koh + 1 casa no ângulo, altura 0..2, aproximação de 1/4 por tick, ângulo +0x40..0x5F, giro -0x80; início em lados opostos.
- Cor pelo elemento: sem elemento amarelo, fogo vermelho, água azul, vento verde; saturação por vértice conforme a profundidade (frente mais clara). As cores azuis gravadas na malha são sobrescritas no original.
- Semitransparente (50/50), familiar visível dentro com metade do tamanho. Som 0x802.
- Ajustes do remake: encolhimento contínuo até a metade (original vai a 1/4 e salta para 1/2); sprites altos podem reduzir até 0,35; sombra do chão oculta enquanto está no cristal; espera da plataforma = 16 ticks. Curva da plataforma e som `Tower/ElevatorAscent` mantidos. Terremoto e armadilha Go Up inalterados.
- Conferido: balanceamento de chaves, diffs e referências. Pendente: compilar e testar no Play. Backups em `Validation/ElevatorCrystal/Before/`.

## 2026-12-01 — Cenas do Beldo conforme o original

Pedido: mostrar as imagens no diálogo do Beldo como no original e corrigir o que faltasse.

Fontes: scripts em `DUNGEON.BIN` (aparição do 31F a partir de cerca de 0x1274800, repetida a cada 0x6000 bytes; confronto cerca de 0x135CD00; final cerca de 0x135E300), funções de imagem 0x8016F834..0x8016FAFC, VM de scripts em `engine/script` e `display_speaker_name_plate`.

- Códigos confirmados: `57 NN` nome/retrato do falante; `1C NN VV` expressão só para a próxima placa (depois volta ao padrão); `53 NN VV` troca o padrão; VV=FF sem retrato; `09 00` texto instantâneo; `1D` voz XA; a página só vira depois que a voz termina. (Corrige a nota antiga de que `1C` valia até o fim do script.)
- 31F: 14 falas originais no lugar de 2 inventadas.
- 40F: 3 falas de abertura que faltavam; 18 ilustrações (128x128 em x=96,y=10 de 320x240; a anterior sobe 8 px/tick por 17 ticks e desce atrás da nova; a última sobe 20 ticks); vozes 1..6; sons 0x601/0x602/0x605; retratos do original, ocultos no flashback.
- Final: falas originais do Kewne e do Beldo com retratos, e a escolha "Até que um que fala não é nada mau" / "Traição não se perdoa". Recusar remove o Kewne (grupo, bolsa e alojamento), tira-o da recepção em casa e grava as flags 0x1391/0x1392 (interpretação da rotina 0x800F6490).
- Mantido do remake: gatilhos (proximidade; resgate exige Kewne vivo), página de vitória direta e recompensa (Seraphim + ovo).
- Não recriado: poses dos atores entre as falas (há uma pausa curta).
- Ferramenta: `Tools/extract_beldo_scene.py` (imagens e vozes em `Resources/Tower/Retail/Beldo`).
- Conferido: balanceamento de chaves e referências. Pendente: compilar e testar no Play. Backups em `Validation/BeldoScene/Before/`.


## 2026-12-01 — Title crystal and remaining tower elements HD (Codex)
Title crystal imagegen14frames7x2 installed via AssetMode overlay3584x1024; native timing and Classic448x128 unchanged. TitleMainOptionCount3 removes Gallery row/keyboard/dispatch; invalidfourthselection guarded. RefreshTitleCrystalStyle updatescachedtexture. EditorTitleCrystalHD validation14UV/4styles/timing/3options passed.
Tower:26wateroverlays256px,26existing2xatlaseswithregisteredpage99U0..95/V0..127motifs+firstfloorpage98top128square;nativealpha/UV/combo/Classic/priorHDoutsidepatch preserved. WaterRepeat/BilinearHD/PointClassic/cacheoffsetsrefresh. imagegen sources/prompts/backups ArtExperiments/TowerElementsHD;installer+checker+Documentation/TowerElementsHD.md. Existingtrapicons/flames/naturalfoliage/particles retained. NewTowerObstacleArtView facetedrock/beveledice+painted512textures,styleevent/cache/cleanup,roots/physicsunchanged;iceHDmesh-.55worldcompensatesKohCellPositionfootbias,Classiccube/tint/offset preserved. Shaderlightpoolswarmup included. FirstshaderundeclaredLightPoolsfixedcorrectinclude;earlypreviewleaked2Plane/2PreviewlightremovedbypreciseagentinspectionandfixturechangedPreviewRenderUtilityonly.
Offline52water/atlasfingerprints,seams,alpha,unchangedHDregionspassed. Editor26atlasimports52loads26tables;water104bindings/styles/offset16nativeupdates0bytes256calls8GPU;nativegeometry12GPU;obstacle8style+8actualfactorycache/lifecycle/ground+4GPU2anglesbothstyles passed. Recompile0errors/preexistingUAC0005warning;latestup-to-date0errors0warnings. Historicalpreviewwarningsnotruntimeerrors. NoPlay/PlayerPrefs;fulltraversal/WebGLnotrun. Graphify30547nodes89496edges896communities;6preexistingJSONASTfallbacksretained. Docs/indexupdated.

## 2026-12-01 — IA de posicionamento e decisão de monstros e familiares
Pedido: deixar o comportamento o mais próximo possível do original; familiares se perdiam quando Koh andava na diagonal e inimigos não atacavam na diagonal.
Fontes: `azure-dreams-decomp-master` (`update_actor_proximity_flag`, `select_creature_action_and_target`, `choose_best_eligible_entry`, `choose_usable_ability_or_attack`, `check_diagonal_side_height`, `choose_and_step_actor_path`, `select_actor_route_target`, `get_rounded_facing_and_rounding_flag`).
- Causas: distância Manhattan (diagonal valia 2) no contato, no ataque e na perseguição; o resolvedor de turnos do Core barrava diagonais rentes a bloco não pisável (só o Koh era isento).
- Novo `TowerGameController.ActorAI.cs`: distância em quadrados (Chebyshev), percepção com histerese (recupera na mesma sala ou a menos de 3; perde a partir de 6 fora da sala), golpe nas 8 direções (altura menor que 2 blocos, sem parede ao lado da diagonal), laço de passo 0/±45/±90/±135/180, rota de porta em porta e por corredor, escolha de alvo (mesma sala; em corredor só vizinho), cantos abertos só durante `ResolveTurn`.
- Valores da IA no original (mapeamento inferido dos textos do menu e do `switch`): 0 agressivo, 1 direto, 2 apoio com magia, 3 seguir, 4 parado.
- Ordens: Parado só golpeia vizinho; Seguir não ataca; Preferir magia cura com HP baixo (max/(nível/2+2)), protege e mistura com o golpe do Koh; Direto busca alvo a menos de 3; Agressivo busca na sala (corredor menos de 4) e usa magia ofensiva em 1 de 4 turnos; Koh dormindo/paralisado/sapo faz as ordens não agressivas virarem Direto; familiar sem contato vagueia. Cego só anda. Mix Magic é recurso do remake, mantido.
- Adaptações: monstros planejam do mais próximo ao mais distante do Koh; chance (21,25%) e alcance 2..4 das magias mantidos; lógica de espécies, ladrão, sino sagrado e ataque à distância do Troll mantidos (no original o Troll precisa de arco); duelos roteirizados sempre miram o Koh.
- Não portado: cura própria de monstro inimigo; golpe confuso atingindo o próprio lado.
- Testes atualizados: `FamiliarTurnSequenceTests` (inclui contato na diagonal) e `TowerMovementIntegrationTests`.
Conferido: balanceamento de chaves, referências e simulação em Python do passo de formação na diagonal (sem perda de contato). Pendente: compilar, rodar os testes e testar no Play. Backups em `Validation/MonsterAI/Before/`.


## Objetos dos interiores e pratos HD com volume (2026-12-01, Codex)

- TownInteriorScene.HdObjects registra 777 overlays em 42 salas, por topologia exata dos tiles nativos; preserva paletas, alpha, UVs, wallpaper, materiais compartilhados e restaura Classic. Shader InteriorObjectSurface adiciona relevo suave; painéis recuados/molduras/sombras pintadas reforçam armários/estantes. Mantém alpha cutout, chave de fundo e KohWallFade do TownCaptured para não criar áreas pretas nem bloquear a câmera. Sem mudança em colisão/geometria.
- Bottle/Glass/TableProp/SmallCloth têm arte imagegen até 2048px e bounds/pivôs nativos. TownObjectSpriteView faz troca por AssetMode, cache e destruição dos sprites próprios, sem Update.
- Fonte dos pratos originais localizada no rip Davias 128x71 em ../extracted_assets/spriters_resource; a imagem 512px dentro de Assets era interpretação pintada, não fonte Classic. Tools/install_restaurant_dishes_hd.py importa 12 artes/15IDs; sushi compartilha travessa nas quatro cores. Associação comida-ID é inferência visual, não tabela VM decodificada. HD em vista 3/4 com borda espessa/comida elevada; são sprites com sensação de volume, não malhas novas.
- Patty serve o ID escolhido; Dar/Bet/Hunter usam três escolhas distintas aleatórias dos dez pratos com preço estritamente menor que 300G; copo do Hunter também usa arte original/HD. Guarda PattyAloneInRestaurant continua escondendo pratos.
- Validado fora Play:777links/6044stylechecks/1510slots nativos preservados;8salasGPU+8closeups;15IDs/60style/30cache/3000pedidos/16props. Compile0erros,1warning UAC0005 pré-existente. Nenhuma escrita PlayerPrefs. Detalhes/limites Documentation/InteriorObjectsHD.md e RestaurantDishesHD.md. Compras animadas separadas da general store continuam com pipeline nativo; este lote restaura móveis das salas capturadas.

- Validação final:4GPUviews dos15pratos sobre mesa a .78;AlphaClip real13196pixels de fundo/22503opacos,0errosShader;8salasGPU rerodadas após correção. Graphify30640nodes/89856edges;índice415C#/269Python/301pastas atualizado.

## 2026-12-01 — Habilidades de espécie, cura própria, golpe confuso e Troll

Pedido: Dreamin faz o alvo dormir com hipnose, Volcano/Snowman e demais monstros com ações próprias (ex.: Weadog joga carne e rouba MP) conforme o original; Troll não ataca de longe sem arco; portar a cura própria dos inimigos e o golpe confuso no próprio lado.

Fontes: `dungeon/actor/select_creature_action_and_target.c`, `dungeon/monster/*`, `feed_actor_restore_mp`, `has_low_actor_mp`, `apply_attack_power_and_element_effects`, `distribute_experience_and_report_gains`.

- Novo `TowerGameController.SpeciesAbilities.cs`: Dreamin, Zu, Mandara, Noise, Cyclone, Blume, Baloon, Saber/Snowman (quebram obstáculos) e Weadog (carne), para selvagens e (exceto Blume) como comando de familiar. Glacier agora lança um bloco de gelo que rola e empurra (substitui a parede). Tabela em `Documentation/MonsterTraitsAndAbilities.md`.
- No original o Volcano cria uma pedra comum (não há pedra de fogo) e quem usa gelo é o Glacier; Snowman só quebra obstáculos. Roubo de MP do Weadog não foi encontrado: mantido o dreno de 1/4 já pedido antes.
- Item Carne: com menos de 64 MP o monstro/familiar vai até ela e come sem recuperar MP (como no original); dada na mão recupera 10 MP. Anorexia recusa qualquer comida.
- Cura própria: Battnel e Nyuel (DeHeal) com HP baixo. Confuso (selvagem ou familiar) acerta qualquer vizinho; monstro que derrota monstro fica com a experiência.
- Troll só ataca de longe com o Bow Gun, sem sorteio.
- Adaptações: alvo adjacente em vez da casa à frente; habilidades selvagens desligadas se confuso; mapeamento da IA no latido do Zu inferido; afinidade elemental do bloco de gelo não portada; visuais reaproveitados e mensagens novas.
- Falta: comandos de Golem, Tyrant, Killer, Stealth, Pulunpa e Blume.

Conferido: revisão estática (chaves, nomes duplicados, tipos da DLL e assinaturas). Pendente: compilar e testar no Play. Backups em `Validation/SpeciesActions/Before/`.

## 2026-12-01 — Aviso de cor no vídeo dos créditos

Pedido: aviso "Color primaries 0 is unknown or unsupported by WindowsMediaFoundation" em `StreamingAssets/Media/Ending/Credits.mp4`.

- O arquivo não declarava o padrão de cor. Marcado como BT.601 (o que melhor reproduz a folha de sprites original) sem recodificar; quadros e áudio idênticos.
- `Tools/build_credits_video.py` passou a gravar as mesmas marcas.

Conferido: ffprobe e hashes de vídeo/áudio. Pendente: confirmar no Unity que o aviso sumiu. Backups em `Validation/CreditsColor/Before/`.

## 2026-12-01 — Escolha dos tiles da torre

Pedido: verificar se o tile usado em cada parte da torre segue o original; alguns do chão pareciam errados.

- Desenhador (`TowerGameController.RetailFloorMesh.cs`): faces, UVs, CLUT e ocultação conferidos com `render_map_cell_mesh.c` nas geometrias 29/2A/2B; nenhuma diferença na escolha das faces.
- Causa do chão errado (modo Redesigned): a transferência de cor do HD (`colour_variant`) mantinha cor e desenho da arte gerada em outras paletas. Agora cada tile 32x32 usa cor/forma do original e só soma detalhe pintado onde ele coincide. 26 atlas reconstruídos; Classic intacto. O visual fica mais próximo de uma ampliação suavizada.
- Água: 11 temas passam a ampliar o quadro original (a arte gerada tinha outro desenho).
- Gerador: `ClearRegion` limpava uma coluna deslocada (`clear_region_grid_rectangle` usa base uma célula à esquerda). Elevador dos andares aleatórios: a célula agora fica 0x20 abaixo, como em `place_random_floor_elevators`.
- Inferência/adaptação: andares da Segunda Torre continuam com variante de textura própria do port.
- Conferido: tipos de célula, bordas, remendos de altura, pilares, corredores, entradas de sala e xadrez de piso contra `generate.c`; medição numérica e comparações visuais das texturas. Pendente: compilar/jogar; não re-conferidos linha a linha o teste de caminho (`mark_path_through_neighboring_tiles`) e a extração dos layouts fixos. Backups em `Validation/TowerTiles/Before/`.


## Interiores HD: pisos, paredes, canteiros, gaiolas, mesas, pilares e palco (2026-12-01, Codex)

- Imagegen:19folhas com293topologias de pisos/paredes + gaiola, tecido Fortune, pedra altarJorda, conjunto3pilares/ceramica e madeiraencerada. Tools/install_interior_details_hd.py integra1331atlases1024 em42salas/13575patches, preserva alpha/originais/pixelsHDfora das ilhas. Backups/manifests/PROMPTS em ArtExperiments/InteriorDetailsHD e InteriorSurfacesHD. Reutiliza TownInteriorScene.HdObjects/AssetMode, sem mudança C#runtime/colisão/UVs.
- Gaiolas MonsterShop page6CLUT29327/UVx64y96; Fortunecloth page150CLUT28992/x96y0..64; altarJorda page21CLUT28739/x64y224; basecanteiro azul/branco librarypage21CLUT28865/x224y128 e variantes; pilaresTemple2slots33..40 explícitos (CLUTs29126..29133), inclusive paletas cujo colapso de cores impede assinatura exata. Shader InteriorObjectSurface existente mantém cortes de alpha e parede/câmera.
- Palco correto confirmado por TheaterStageCentre(26.5,1,14.5), TheaterStage.cs: superfícies3/8/15/16/17/18/33 emy1, piso x19..33/z9..19. Madeiraencerada aplicada só nestas7ilhas; candidatos iniciais emy3/3.25 eram móveis e tiveram pixels restaurados. Fontes clássicas intactas. Madeira usa brilho pintado/satinado, não sistema de reflexos novo.
- EditorNoPlay:1511stylechecks/1354HDassignments,510floors+170walls semfaltantes,hashgeometriaUVpreservado;1331imports/2662platformchecks;84GPUrooms+28GPUobjects+14GPUstage. Offline1331SHAalpha. Compile0erros,Console0erros1warningpreexistente;semPlayerPrefs. Fundopretoarcade3cores e páginasexternas10/13mantidos. Documentation/InteriorSurfacesHD.md. Não houve revisão em partida/Play.


## 2026-12-01 — Building exteriors HD (Codex)

Imagegen repainted191 exterior motifs in12 reference grids plus5 door styles. Installed155 HD atlases/282 native identity bindings/5262 patches under Resources/Reimagined/Town/BuildingExteriors. New BuildingExteriorArtCatalog maps actual Texture2D identities (not ambiguous CLUT filenames); TownExteriorArtView swaps indexed property blocks after town construction/facade/doors, retaining original materials and Classic blocks. No Update, geometry, progression, collision or door-animation changes. Tools prepare/install/check_building_exteriors_hd.py; full details Documentation/BuildingExteriorsHD.md.

Offline source hashes/alpha/untouched regions passed. Actual125 runtime town materials resolve to inventory sources. Editor catalog/import/lifecycle checks and4 style swaps passed;10 city GPU views plus24 construction GPU views/104 slots passed and inspected. HD mipmaps/trilinear/aniso4 preserve alpha coverage; native imports untouched. CLI1.1.0 current; compile0errors, finalConsole0errors/1preexistingwarning. Graphify30741nodes updated (12largeJSON AST warnings preserve priorrecords); CODE_INDEX regenerated. No Play, PlayerPrefs writes or WebGL build. Previews are isolated captured geometry, without runtime Cherrlrepair/proceduralvegetation/door animation.

## 2026-12-01 — Desempenho da cidade e transição das portas

Pedido: melhorias de desempenho na cidade e fade-out/fade-in suave ao entrar ou sair de uma construção.

- Colisão da cidade (`TownSurfaceIndex` em `TowerGameController.RetailTown.cs`): paredes (621), ponte (198) e pedras (54) ficam em baldes de 2 unidades; cada consulta testa só os triângulos próximos (mesma ordem e mesmo resultado).
- `ActorGroundShadow`: a altura do chão só é consultada quando o ator se move ou a cada 20 quadros.
- Vegetação natural: ~80 plantas combinadas em malhas por bloco de 32 unidades e material (menos draw calls; posições de mundo iguais, vento inalterado).
- Portas (`TowerGameController.DoorTransition.cs`): escurece em 0,22 s enquanto a sala carrega, troca com a tela preta e clareia em 0,4 s com o Koh já livre. Duração é adaptação do remake, não do original. Cenas com tela preta própria (prólogo, volta do Beldo, passeio da Vivian, corrida, retorno da torre) não mudam.

Conferido: revisão estática (nomes e retornos). Pendente: compilar, jogar e medir no WebGL. Backups em `Validation/TownPerformance/Before/`.

## 2026-12-01 — Reencontro com o Kewne no andar 40

Pedido: se Koh não perdoar o Kewne, na próxima ida à torre ele está caído no andar 40, sem MP; jogando uma erva ou fruta nele, recupera MP, agradece e volta.

- Conteúdo exclusivo do remake (`TowerGameController.KewneReturn.cs`): aparece no local do Beldo, deitado e piscando em azul, até ser resgatado.
- Só erva ou fruta arremessada o acorda. Fala: "I knew you would come back! Thank you so much!" / "Eu sabia que você ia voltar! Muito obrigado!".
- Volta com nível, atributos e apelido salvos, HP/MP cheios; vai para a bolsa ou, sem espaço, para uma vaga da Monster Hut. Sem vaga nos dois, o arremesso é recusado e o item fica na mão. A flag 0x1392 é limpa.
- Saves em que ele já tinha partido antes desta mudança recebem um Kewne de nível 1. A mensagem de chegada ao andar é adição do remake.

Conferido: compilação no Editor (log sem erros). Pendente: jogar. Backups em `Validation/KewneReturn/Before/`.

## 2026-12-01 — Nico sai com o Ghosh na comemoração da fonte

Pedido: fazer os dois saírem, como no original.

- A Nico segue o Ghosh pelo mesmo caminho em volta da fonte e os dois são removidos ao fim (`NicoFountainStaging.cs`, `GhoshStory.cs`). A distância de 1,2 bloco é adaptação.

Conferido: compilação no Editor. Pendente: jogar a cena. Backups em `Validation/NicoGhoshLeave/Before/`.

## 2026-12-01 — Vapor no banho e no prato

Pedido: vapor na cena de banho (livre para inventar) e um pouco de vapor no prato do Koh quando a Patty serve.

- Adição do remake: `SteamPlume.cs` + `Resources/Shaders/Steam.shader`. No banho a quantidade cresce com o nível da casa. No restaurante só o prato do Koh solta vapor, em qualquer prato (inclusive os frios), enquanto está na mesa.

Conferido: compilação no Editor e do shader. Pendente: ver nas cenas. Backups em `Validation/Steam/Before/`.

## 2026-12-01 — Cena do anjo do prólogo mais suave

Pedido: melhorar as nuvens e deixar a cena menos quadriculada e mais suave.

- Nuvens (`TowerGameController.Prologue.cs`): novo ruído de gradiente repetível e distorcido, sombreado azulado e três camadas com velocidades diferentes.
- Anjo HD: o brilho tinha transparência em blocos quadrados; foi refeito com queda suave, mantendo os pixels do personagem e da auréola (`Tools/smooth_opening_angel_aura.py`, precisa de scipy; rodar uma vez após reempacotar o atlas e depois `measure_opening_angel_alignment.py`). O atlas Classic não mudou.

Conferido: prévias fora da Unity. Pendente: ver a cena e o tempo de geração das nuvens no WebGL. Backups em `Validation/PrologueClouds/Before/`.

## 2026-12-01 — Partículas novas (fumaça e pixels roxos)

Pedido: efeitos de partículas melhores no lugar da fumaça padrão e dos pixels roxos.

- Causa: os materiais dos 6 prefabs em `Assets/Resources/FX` não têm textura; cada partícula virava um quadrado sólido.
- `ParticleFxLibrary.cs` monta fumaça, poeira, magia, raio, fogo e água em código e o pool usa essa versão no lugar do prefab (vale para Classic e Reimagined). Shader novo `Resources/Shaders/ParticlePuff.shader`; brilhos, estrelas e anéis usam `DustMote.shader`. Os prefabs ficam como reserva caso os shaders não carreguem.
- Só no Reimagined: orbe de magia/impacto liso no lugar do sprite de 9x9 pixels e explosão de partículas na armadilha de explosão (mesma duração).
- Visual criado para o remake, não vem do original.

Conferido: prévia simulada fora da Unity e revisão estática. Pendente: compilar, ver na cidade e na torre, WebGL. Backups em `Validation/ParticleEffects/Before/`.

## 2026-12-01 — Brilho dos itens raros sem quadriculado
Pedido: "melhore o bloom dos items raros, está quadriculado ainda".
- Causa: o halo (sprite HDR + bloom) era desenhado dentro da grade de 480p/240p e ampliado com filtro de ponto, então virava blocos.
- Agora `Resources/Shaders/RareGlow.shader` é um passe do `AzurePostProcessFeature` depois da ampliação, na resolução do alvo da câmera: queda suave, estrela fina que cintila, mistura "screen" (sem disco estourado), mais fraco em cima do item, escondido atrás de paredes pela profundidade, com dither. Até 16 por quadro.
- `GlowHalo.CollectScreenGlows` entrega posição/raio/cor; os sprites antigos ficam escondidos enquanto o passe roda e voltam se ele não rodar. Vale para raros, ovos e itens de missão. Braseiros e o bloom geral não mudaram.
- Efeito de remake (o original não tem esse brilho). O brilho fica liso por cima da imagem pixelada e não passa por névoa, vinheta nem quantização retrô.
Conferido: prévia em Python (simulação, fora do Unity) e revisão do código. Pendente: compilar no Unity e ver em jogo (posição sobre o item, paredes, 240p/480p/Nativa). Backups em `Validation/RareItemBloom/Before/`.

## 2026-12-01 — Sons das armadilhas iguais ao original
Pedido: "corrija o som das armadilhas para ser exatamente o mesmo do original".
- Origem: tabela de armadilhas `D_800DF2A8` e `src/dungeon/effect/trap.c`; não existe som genérico de disparo. 0x614 é só da Subida; 0x614 e 0x615 nem tinham WAV (ficavam mudos).
- Por armadilha: Subida 614; Caos 611; Lentidão 615; Sono 520; Cegueira 612; Veneno 608; Sapo 613; Selo 70A; Teleporte 705; Ferrugem 615 só se enferrujar equipamento; Bomba 817 + 601 se acertar; Impacto 50D, 701 no tick 12, 601 na queda (tick 23, 30 ticks/s); Prisão 50D, 701, 612; Inversão 818 ao virar e ao voltar; Fenda/Elevação 818 quatro vezes (a cada 8 ticks) na mudança e na volta; Despertar mudo. Descida é do remake e usa 818.
- Caos, Lentidão, Sono, Cegueira, Veneno, Sapo, Selo, Prisão e Ferrugem ficam mudas quando o alvo (não Koh) está fora da tela (flag 0x8000 interpretada como fora da tela).
- Áudio: `Tools/render_trap_sfx.py` gera `Sfx/Retail/Trap*.wav` como a SPU toca (loop dos blocos, envelope ADSR, afinação e volume do driver, reverb Studio C em 817/818). Aproximações: interpolação gaussiana calculada, filtro de reamostragem do reverb simplificado, profundidade do reverb da inicialização (0x3C00).
- Código: novo `TowerGameController.TrapSounds.cs`; `Traps.cs`, `ItemEffects.cs` (RustEquippedGear retorna bool), `Movement.cs` (fim da Inversão). A pedra do Impacto agora cai no tempo do original.
- Fora do escopo: os outros WAVs de `Sfx/Retail` continuam gerados sem envelope por `extract_retail_sfx.py`. Várias armadilhas do original podem falhar por sorteio (sem som); o remake só sorteia na Prisão e isso não mudou.
Conferido: seletores e tempos contra o decomp, bancos de som confirmados pela tabela do SLUS, WAVs gerados e medidos, revisão estática. Pendente: compilar no Unity e ouvir em jogo. Backups em `Validation/TrapSounds/Before/`.

## 2026-12-01 — Corrida de cavalos portada do original
Pedido: controles iguais aos originais quando o Koh pilota, outros jóqueis com a textura do Nyuel com jóquei, menu da corrida no padrão do system design.
- `NyuelRaceSimulation.cs`: porte tick a tick (30/s) da corrida de `TOWN.BIN`: ○ avança (tocar repetido trota mais rápido), × recua, △ pula, esquerda/direita viram; pista, obstáculos, checkpoints e rotas dos rivais lidos do original.
- Regras originais: 4 voltas, termina quando 2 cavalos completam, recorde é a melhor volta (`racetrack.best_lap_ticks`), contagem com a câmera girando, câmera atrás do cavalo.
- Rivais (e o 1º cavalo no modo assistir) usam `Monsters/RetailActions/monster_0e` / HD `NyuelMounted` com as paletas fogo/água/vento; o cavalo do Koh e os do saguão continuam sem jóquei.
- Menus de bilhetes e resultado, HUD e instruções do Silver (texto original com as teclas atuais) seguem `Docs/UI_DESIGN_SYSTEM.md`.
- Adaptações: teclas E/Q/Espaço, distância da câmera 10, quarto cavalo no modo assistir, ordem dos 2 que não terminam. Efeitos sonoros originais da corrida não portados.
Conferido: dados da pista sobre a geometria capturada e simulação em Python (rivais completam as 4 voltas em ~61 s, 200 corridas). Pendente: compilar no Unity e testar em Play Mode. Backups em `Validation/Racetrack/Before/`.

## 2026-12-01 — Confronto com Beldo no andar 40
Pedido: animação do Beldo rindo no combate, modelo com o braço de Kewne segurando a espada após o diálogo e o último ovo com o símbolo mágico brilhando no centro da sala.
- Arte e som originais extraídos por `Tools/extract_beldo_boss.py` (banco 56 do `DUNGEON.BIN`): `Resources/Tower/Retail/Beldo/Boss.png/.json`, `Symbol.png`, `Sfx/Retail/819.wav`. Usados nos dois modos de arte (o HD não tem o braço nem a espada).
- Diálogo: fusão (43 quadros), gesto em "The blood is yours", após "Break this spell!" vira para o centro, invoca a espada (quadro 26 solta o selo, 31 pega a espada, 36 toca 0x819, 44 fica com a espada). No resgate ele treme e Kewne se separa.
- Combate: parado com o braço, ri 18 quadros a cada 60–123 quadros.
- Sala: círculo aditivo 3×3 girando e pulsando, ovo Hikewne flutuando (32 ± 8, ciclo de 80 quadros), espada cravada em (32,33) que pisca; o centro fica fechado durante a luta.
- Mudanças para seguir a encenação original: Beldo começa em (32,37) (antes 32,24) e a câmera chega ao andar virada 180°, focando o Beldo na introdução.
- Adaptações: o diálogo continua começando por proximidade (≤ 8 casas, o original começa ao chegar); o passo de uma casa antes da invocação e o golpe especial não foram portados; o momento em que a espada some do chão (quadro 31) é inferido das poses; o ovo no chão é cenário, a recompensa continua na vitória.
Conferido: poses extraídas contra a decodificação, sprites ampliados, posições no layout do andar, revisão estática. Pendente: compilar no Unity e testar em Play Mode. Backups em `Validation/BeldoCombat/Before/`.

## 2026-12-01 — Otimização de memória/formatos (WebGL)

Pedido: verificar compressão/formato de arquivo, pré-carregamento e melhorias de RAM.
- Auditoria: Resources/Reimagined tem 1,37 GB de PNG (Town 1,0 GB, Monsters/HD 255 MB); no perfil WebGL quase tudo estava em RGBA32 sem compressão (~16 GB se tudo carregasse; limite do WebGL é 2 GB).
- 1716 texturas grandes passaram para DXT5 no perfil WebGL (`Tools/compress_webgl_textures.py`, `--revert` desfaz). Dimensões mantidas porque o JSON do atlas HD valida o tamanho; máscaras `_VariantMask`, `_Lut_` e pixel art ficaram de fora.
- `TowerGameController.MemoryTrim.cs`: a cada `ClearGenerated` limpa o cache estático de máscaras HD. Um `Resources.UnloadUnusedAssets` extra foi removido: descarregava texturas seguradas só por MaterialPropertyBlock (exteriores e objetos de interior ficavam cinza).
- Áudio já estava ok (Vorbis, CompressedInMemory, música em StreamingAssets).
Conferido: contagem de metas e backups (1716). Pendente: compilar no Unity, reimportar e olhar artefatos de compressão, medir RAM no build WebGL. Backups em Validation/WebMemory/Before.


## 2026-12-01 — Fonte, rampa e praça HD; transparência da parábola (Codex)

27motivos imagegen integrados em154atlases/292aliases/487patches, mantendo alpha eHD prévio fora das ilhas. Catálogo final328fontes/176overlays. Fonte/pisoazulbranco/acessoentrecanterios conferidos em8vistasGPU+4fluxo/4swaps; geometriaUV eSHA fountain.bytes intactos. TownWater usa AuthoredAtlasSize para preservar32texels lógicos/fluxo comatlas1024; Classicretémcaminho nativo. Jato parabólicoHD tem alphafinal multiplicado.45 (55%menosopaco), baciaClassicintactos. Documentation/FountainPlazaHD.md contém limites,evidência ecomandos.

EditorfinalforaPlay/nãocompilando/failedfalse/shadersemerror/Console0erros1warningpreexistente. RecompileCLI anterior timeout; fixture executada eestadoEditorposteriorconfirmamcompilação. SemPlay/saves/WebGLbuild. CompressãoWebGLDXT5 dos176atlasconfirmadapreservada; importeradaptaDXT5WebGL/RGBA32Standalone. Codeindex eGraphify30763atualizados.


## 2026-12-01 — Bloco cinza gigante na loja (Codex)

Inspeção somente-leitura dos renderers encontrou um objeto Cube raiz da ReimaginedDemo, centro(16.5,1.5,11.5),escala(5,5,5),malhaCube,materialURP/Lit semtextura,somenteTransform/MeshFilter/BoxCollider/MeshRenderer. Corresponde ao bloco da captura. AuditoriaYAML deScenes/Prefabs não encontrou oobjeto oufileID1948478435: objeto transitório da sessão,origemdesconhecida,nãoatribuiràarteHD. Desativado apenasesseobjeto comguardas exatas de nome/posição/escala/cena/material/ausênciadescripts; operacaoreversível,saves/input/partida não conduzidos. Validation/GrayCube/result.json registra1objeto. VerificaçãoposteriorzeroCubostestevisíveis;Console0erros0avisos/compilationFailedfalse. Nenhumscript,assetouarquivoScene alterado;nãohápatchpersistente aaplicar. Se reaparecer investigarcriador;independentedeMemoryTrim (remoçãoUnloadUnusedAssetsjádocumentadapeloClaude).

## 2026-12-01 — Carregamento WebGL: arte HD em streaming

Pedido: não bloquear o jogador com o download de assets no WebGL (mover para StreamingAssets, pré-baixar, ícone de carregamento, máscaras menores, Brotli, caminhos para o TinyPNG).
- Atlas HD de monstros (+ máscaras), objetos de interior e exteriores (1628 PNG, 1,1 GB) saíram de Resources: agora são DXT5 + gzip em `StreamingAssets/HdArt` (358 MB). Gerador `Tools/build_streamed_hd_art.py`, manifest `Resources/Reimagined/hd_streamed.txt`, originais em `Validation/HdMove/Originals` (`Tools/move_streamed_pngs.py --revert` devolve).
- `StreamedTextures.cs`: no WebGL baixa em segundo plano e devolve null até terminar (a arte clássica aparece nesse meio tempo e os views trocam pelo evento `Ready`); no Editor/standalone lê do disco na hora (PlayerPrefs `ad_stream_async`=1 força o modo assíncrono para testar). Pré-download: título (exteriores + casa do Koh) e cidade (monstros, depois interiores). Ícone de skip no canto superior direito pulsa 100%→20% enquanto algo carrega.
- Máscaras de variante reduzidas à metade; compressão do WebGL trocada para Brotli (precisa de HTTPS e `Content-Encoding: br` no servidor).
Conferido: tamanho dos blobs vs. cadeia de mips, decodificação de teste com o Pillow (PSNR ~30 dB). Pendente: compilar no Unity, testar no Play Mode (com `ad_stream_async`=1) e num build WebGL, comparar a qualidade visual. Backups em Validation/HdStream/Before e Validation/HdMove.

## 2026-12-01 — Moinhos, porquinho e detalhes interiores HD
Arte imagegen de7motivos dos moinhos, madeira/lona das pas, atlas do porquinho e246motivos de16folhas dos interiores. Aplicados51atlases exteriores e965interiores/42salas/13137patches; copos/garrafas InteriorProps HD existentes preservados. TownPropDetails + TownNaturalSurface habilitam amostragem pintada somente nas pas HD; oito rotores mantem a quest de Isaac. Pig preserva246vertices82triangulos e giro existente. Documentacao completa: Documentation/RemainingTownPropsHD.md; manifests/fontes/prompts/backups: ArtExperiments/RemainingTownPropsHD.
Integracao respeita a migracao Claude:1016blobs reconstruidos pelo wrapper Tools/stream_remaining_town_props_hd.py usando funcoes do encoder dele, PNG/meta arquivados em Validation/HdMove. Carregador/encoder compartilhados nao foram alterados. Confirmado bug global Y invertido por comparacao GPU (normal59.085/flip2.699); somente1016outputs desta tarefa recebem entrada bottom-up. Comparacao propria apos reconversao normal5.952/flip55.886. Demais blobs seguem pendencia do Claude no HANDOFF; partes do cenario ao redor ainda mostram o erro da migracao na previa do moinho.
Validacao fora Play:965imports;1016hashes nativos/alpha exato e989backups com pixels anteriores fora patches identicos;1511checks de materiais nas42salas e84rendersGPU, geometria/UV intactos;8rotores,8renders do porquinho e4dos moinhos;shader/compilacao0erros0avisos. Nenhum PlayerPrefs escrito. Indice regenerado e Graphify atualizado31130nos/91481arestas. Nao foi executado buildWebGL ou partida; catalogacao de detalhes por geometria e uma heuristica documentada, nao classificacao semantica completa de todo objeto.

## 2026-12-01 — Barraquinha de camisetas Classic e Redesigned
Implementada junto ao center_pop já existente na fonte: camiseta nativa obj_f8f08 (cadeia0x800F8F08) em duas placas, balcão/tampo volumétricos reconstruídos pela screenshot do usuário. Inspeção visual do catálogo type_00 não identificou a malha exata; não alegamos extração do balcão. Texturas Classic do balcão vêm de recortes da captura fornecida; o sprite de camiseta é cópia byte a byte da extração existente. Primeira estampa HD de perfil rejeitada: imagegen refez Koh de frente usando o retrato aprovado. Instalados6PNGs por Tools/install_tshirt_stall_hd.py. Fontes, prompts/proveniência e manifesto ArtExperiments/TshirtStallHD; detalhes Documentation/TshirtStall.md.
TownSouvenirStallView e TowerGameController.TshirtStall.cs novos; FountainTownspeople cria com a condição existente da fonte, Movement inclui colisão retangular analítica e Town.cs conversa de3m através do balcão. AssetMode.Load e eventosChanged/StreamedTextures.Ready mantêm compatibilidade com a migração de Claude, sem editar o carregador/encoder. Pequenos recursos seguem em Resources como InteriorProps.
Validação isolada foraPlay:6imports,4trocas de arte, Configure idempotente, UV/malhas preservados,6pontos de colisão e6rendersGPU dos dois estilos com oyaji real. Compile0erros; warningUAC0005preexistente no teste PipelineDisconnectedResponseTests. Console0erros,1warning; sem saves/PlayerPrefs. Sem partida/buildWebGL. Índice e grafo atualizados31157nós/91578arestas.

## 2026-12-01 — Barraca dos bolinhos de polvo Classic e Redesigned
Substituido toldo/icone suspenso de primitivas por TownOctopusStallView: fachada volumetrica baixa, vao recuado, balcao e3bandejas. Classic reconstruido com recortes/mascara da captura fornecida; os sprites f8f14/f8f20/f8f44 tem composicao/paletas nao confirmadas para a bandeja mostrada, e nao foi recuperada a malha exata. HDimagegen de fachada/bandeja, madeira do balcao compartilhada com TshirtStallHD.12PNG por Tools/install_octopus_stall_hd.py;prompts/proveniencia emArtExperiments/OctopusStallHD;docDocumentation/OctopusStall.md. AssetMode.Load eReady respeitam pipelineClaude,semalteraroencoder/carregador.
CreateOctopusDumplingStall mantem anchor37,55 eguardquestmoinhos. NovoShinspot+.9,arteyaw180;2retangulos parafachada/balcao. Trecho a partirTakoyakiGiftFlag permanece byte-equivalente:preco100G,presente4811,falas/compra intactos. GeometriaCounterMesh compartilhada internamente com TownSouvenirStallView semmateriais mutaveis compartilhados. Fundo da porta a zLocal=-2.1 evita cortar cabeca do billboard inclinado.
ValidacaoforaPlay:12importsNPOTpreservados,4modos/Ready,idempotencia3filhos/3renderers,Food12vertices18indices,UV/geometria e3checksfootprint/guard;6GPU3angulos2estilos comsinnreal,revistos aposcorrigirorecorte dacabeca. CompileConsole0erros0avisosatuais;umUAC0005preexistente foi mostrado na primeira compilacao. Semsaves/PlayerPrefs/partida/buildWebGL. Indexregenerado eGraphify31187nos91678arestas.

## 2026-12-01 — Canteiros, pontes, cassino, boliche e props HD

Imagegen criou 33 motivos registrados por UV, tres moedas e esmalte verde da bola. Instalados30atlases1024/50patches +4props512 somente Redesigned, mantendo hashes Classic, alpha e pixels HD anteriores fora dos patches. Town aliases34; 14town atlas/17patches mais15minigame e1slot. Pontes de pedra verificadas por150faces nativas; canteiros selecionados por proximidade das flores/altura (inferencia geometrica, documentada). Arte e prompts em ArtExperiments/CivicMinigameHD; ferramentas prepare/map/install/stream/check_civic_minigame_hd.

MinigameTextureBinding atualiza malhas/moedas por estilo e Ready, mantendo moedas com footprint identico. BowlingBallHdView usa esfera64x32 com winding externo e restaura mesh/material/MPB Classic, sem mudar fisica ou olhos. CasinoHdArt le textura GPU comprimida e anima rolos em256/1024, usando fonte nativa do cache de TownInteriorScene e evento apos refresh de materiais; estado e premio preservados. Nao alteradas regras de aposta.15blobs desta tarefa convertidos bottom-up pelo wrapper localizado, PNGs/.meta arquivados pareados; encoder/carregador compartilhado Claude preservados.

Validacao foraPlay: offline30atlases/50patches/4props/15blobs; GPUorientacao15; sete modelos/UVs,3coins atraves4swaps, bola smooth/restauracao/winding;18casos slots clipping/escala/scroll, GPUreadback e cache nativo, dimensoes por estilo e premio. Capturas GPU props, roleta superior, atlas real dos rolos e cidade revisadas. Compilacao0erros, Console0errosatuais; UAC0005preexistente PipelineDisconnectedResponseTests. Sem gameplay/PlayerPrefs/save ou buildWebGL. Evidencias Validation/CivicMinigameHD e Documentation/CivicMinigameHD.md. Indice regenerado; Graphify atualizado31259nos91881arestas, queries via trampoline ainda falham canonicalizacao.

A captura completa revelou agua branca/laterais azuis/buracos em HD anterior. Diagnostico somente17patches sobre nativo remove esses defeitos: novo HANDOFF para auditar UVs antigos, sem substituir silenciosamente trabalho de Claude. Nao afirmar que todos os objetos do jogo foram convertidos.

## 2026-12-01 - Roupas da Fur, Ghosh HD 404, nyuels, colliders
- **Roupas (Good Vest/Jacket/Trousers/Shoes):** no decomp, `town_map_mod_yorozu_item` ignora os tipos 24-27 (caem no `default`), então não aparecem na casa. Removidos os primitivos de `HomeDecorationCopies`; compra mostra só "Muito obrigada!". Nenhum script alterando a aparência do Koh foi achado.
- **Ghosh de maiô:** `GhoshSwimsuitPortrait` agora é `Dialogue/Ghosh_variant2_frame0` (o HD nunca existiu).
- **Nyuels da corrida:** `PlaceNyuelRacers` soma `RetailTownHeight` sob o corredor. Cabeça atravessando a ponte não tratada à parte.
- **Colliders:** hospital 1/2, casa da Cherrl, bar, boliche (`InteriorColliderRooms`) e caça-níquel + telas (`InteriorExtraSolids`, casino_1), medidos de `geometry.json` em vista de cima. Rhodes: mordomo (18,17), Ghosh (19,11).

## 2026-12-01 - Luz HD ao tirar o familiar da bag
Gerada por `Tools/build_bag_light_hd.py` a partir de `ArtExperiments/FamiliarBagLightHD/BagLight-HD-source.png` + saco da `SummoningSheet`: 4 quadros 256x712 (8x o nativo), estágios de altura 40/70/100/100% com leve variação de largura. `FamiliarLightFrames` (Summoning.cs) carrega `Tower/SummoningLightHD` só em Reimagined (PPU 384, mesmo pivô). Não afeta a luz da Monster Hut.

## 2026-12-01 — Todos os objetos comprados para a casa Koh em HD

Imagegen recriou14folhas/134quadros,3atlasbase+2wp1 de malhas e2topologiaswallpaper,5iconescategorias. Tools/install_general_store_hd.py registra frames na caixa alpha nativa e escala4x mantendoJSON; remonta atlas1024x64 dobrados em4faixas, restauraalpha ederiva coreswallpapers2/3. Instalados78PNGsomenteReimagined:14sprites9meshatlases21wallpapers33menus1Tower/MusicBox. Cabeça tigre corrigida porimagegen para2olhos, semolhonatesta. Originais PNG/hash preservados; roupas/bike/booster nao colocados comoenfeites(originais),4presentes do remake fora desta conversao. Resources local, naoalterados blobsClaude. Proveniencia/promptspec emArtExperiments/GeneralStoreHD.

Runtime: HomeGoodsFrames/Material AssetMode, retangulos ePPU escalados4x; novoHomeGoodsHdArt refreshChanged/Ready eKohHomeGoodsView.RefreshSpriteFrames preservamclip/frame/tick. TownInteriorScene wallpapers viaAssetMode; casa2normaliza paraunicoatlas. Iconcachemenus eMusicBoxinvalidam emestilo/Ready; helperRetailArtcompensaPPU MusicBox(tambemDumplings jaexistente) paraevitarcrescimentoHD. Clone/posição/colisões/exame/compra nativos nao alterados. Bilinearsem mipmaps porpackingadjacente,NPOTNone,max8192,StandaloneRGBA32/WebGLDXT5.

EditorisoladoforaPlay:Import78,offlinehashalpha/bounds134,14folhasx4estilos,pivos/worldsize; retencaoclip/ticks;24materiais3casas;42wallpaperparesestilo;iconcache/Ready/MusicBoxfootprint. Render56vistas das28malhas3casas e14spritesem2modos revistos;16GIFsreacoes salvos. Compilecompletedfailedfalse,Console0erros0avisosatuais. Sempartida/saves/PlayerPrefs/buildWebGL. EvidenciasValidation/GeneralStoreHD;Documentation/GeneralStoreHD.md. Indice437C#/300Python/368pastas;Graphifyupdate local viaescalacao31441nos92528arestas(querytrampolinefalhanaexecucaopadrao).

Limitacao: agent nao crioubackupseparado antes de editar runtime; nao fabricar snapshots posteriores como se fossem originais. Trackedfiles contam comdiffgit; novosHomeGoods/KohHomeGoodsViewClaude erampreexistentesuntracked. Arteoriginais naoalterados.
- Novo `TowerGameController.MonsterSpecials.cs`: Golem (soco à distância), Tyrant (fúria x1,3), Killer (golpe empolgado x1,5) e Stealth (invisibilidade translúcida até atacar/sofrer dano), selvagens e como comando de familiar. Valores de duração/multiplicadores são provisórios, não confirmados no C (ver HANDOFF e `Documentation/MonsterTraitsAndAbilities.md`). Nada compilado.

## 2026-12-01 — Koh HD experimental reduzido, guiado pela extração nativa

Pedido: gerar teste reduzido conforme HANDOFF/ArtExperiments/KohHDBase/README-GPT.md. Criado ArtExperiments/KohHDBase/ExperimentalReduced-v1, sem escrever em Assets. Quinze poses: frente, diagonal dianteira e perfil; cada vista idle + colunas nativas de caminhada 1/3/5/7. Células512, grade5x3, PNG2560x1536 transparente. Fonte: koh-retail-locomotion.png; guias smooth/parts/outline e legenda de Claude. Imagegen criou idles primeiro e tiras; nove poses de tiras foram refeitas individualmente, duas laterais refinadas novamente. Prompts/proveniência e tentativas anteriores preservados.

Tools/prepare_koh_guided_test.py seleciona referências e hashes; Tools/pack_koh_guided_test.py registra por escala uniforme/centro/base nativos, monta PNG/GIF e mede silhuetas. Final koh-hd-reduced-final.png conserva14poses registradas e usa apenas em r1/c3 o recorte de alpha previsto no guia (0,799→0,806). Recorte indiscriminado foi mantido como variante comparativa: em r2/c3 removia uma linha nativa do apoio. Final15/15IoU>=.80,min.801,média.850;altura relativa1 e desvio dos pés0. final-validation.json compara cada célula com as saídas do verificador original, confirma4framesGIF e dimensões. validation-carrier17x5 contém70células nativas para compatibilidade do verificador; não são85poses HD e sua média global não mede este teste.

SHA-256 da extração nativa e PNG/JSON HD instalado preservados. Editor fora Play, recompile completed/failedfalse, Console groundTruth0erros0avisos; buffer histórico contém erros antigos, não novos. Sem integração, saves ou teste em partida/WebGL. Revisão visual da folha feita; métricas de silhueta não garantem continuidade perfeita de cabelo/rosto nem equivalência anatômica. Mapas de partes são heurísticos, conforme Claude; detalhes HD são interpretação artística. Folha completa de85poses, costas/corrida e integração não fazem parte deste pedido reduzido. Índice regenerado438C#/305Python. Graphify consultado; tentativa na retomada falhou pelo uv trampoline; nenhuma classeC# alterada nesta tarefa.

## 2026-12-01 — Koh HD completo guiado integrado no Redesigned

Expandido o teste reduzido aprovado para85poses-base:15preservadas +70novasimagegen,5vistas×17colunas(parado/8andar/8correr). Cada nova pose foi gerada individualmente com smooth/parts/outline nativos e idleHD da vista; correcoes anatomicas individuais preservadas com proveniencia. Houve interrupcao de rede/401 doimagegen, retomada semperder arquivos. Fontes/prompts/frames/relatorios em ArtExperiments/KohHDBase/FullSheet-v1. Folha8704x2560/cel512;85/85IoU>=.80,min.800/media.858 pelo verificadorClaude, sem preencher70cels comoriginais como no carrier do teste anterior.

Tools/build_koh_guided_full.py prepare/assemble/install: backuphash+PNGJSONmetas;registro uniforme+recortealpha do guia quando necessario; runtime17x8cel192/3264x1536.85poses+51espelhos,8fasesdiferentes emcada ciclo/direcao. JSONPPU144/pivo96,33 conserva64px48PPU nativos; deslocamentosRunPivotOffsets eclearance deCreateRetailBodyFrame sao incorporados noPNGantesdeespelhar,runClearance3.25nativos. Nenhuma classeC#runtimealterada. Instalados apenasResources/Reimagined/Tower/KohLocomotion.png/json,metas/GUIDsClassicpreservados. BackupBefore e~/edits/orig/KohHDGuided-20261201. Taxas8/10mantidas,acoessemnovaarteseguembancosanteriores.

EditorforaPlay:ImportDefaultRGBA32BilinearClamp/noMips/nonreadable/max4096,544selecoesem4trocasestilo/136spritescache,136alphaBoundsGPUheight/bottom/center<=.03unidadescontraClassic;8direcoesequipamento/levelup,ataque/lift/cachepassaram. Render48celscomspriteefetivoselecionado eGPUisolado:Validation/KohHD/GuidedFull/native-hd-contact.png. Agentfixturesiniciais tinham suposicoes incorretas (pivotcount,readbackspritesdyn,Rendersemquad); rootcorrigiu antes deexecutar, resultadofinalPASS. Compileup_to_date;ConsolegroundTruth0erros0avisos, errosantigosBeldo/TownBridgeTop nohistorico, naoatribuidosatualtarefa. Offlineverifica85poses/8fasesunicas/mirrors/hashes/GIF8quadros/install. SemPlay/PlayerPrefs/saves/buildWebGL. Aaproximacaodecontorno nao certifica continuidadeperfeitadetodososdetalhes, mapasdepartesheuristicos eHDinterpretacaoartistica. Indiceatualizado438C#/308Python;GraphifyCLIuvfalha, pluginqueryrepo tecbravin/azure-dreams-reimaginedrespondemasnapshotantigo1523dc5, conferidocomarquivolocalatual. NenhumarefatoracaoC#exigindoatualizacaodearestas.

## 2026-12-01 — Koh HD: folhas adicionais de ações geradas

Pedido: gerar também ataque, sentado e outras poses no mesmo estilo da locomação aprovada. Entrega em ArtExperiments/KohActionsHD/Guided-v1: seis bancos (attack/dining/lift/sleep/hit/warming), seis masters transparentes 8x, seis compactos 3x, onze GIFs, layout/pivôs/PPU/direções, fontes SHA256, referências, prompts e saídas do imagegen integrado. São 150 desenhos únicos (145 gerados nesta tarefa e cinco idles aprovados reutilizados), cobrindo 257 posições desenhadas e 26 transparentes (20 colunas lift não usadas e seis padding warming). Duplicatas nativas usam exatamente o mesmo HD. Warming preserva linhas por fase, não as interpreta como direções. Armas continuam peças separadas; figurinos banho/maiô/piloto e jovem Koh ficam fora desses seis bancos.

Tools/build_koh_action_hd.py prepara guias por pose e monta células mantendo escala uniforme, base vertical e até meio pixel original de registro horizontal. Guia de alpha dilatado só pode remover até 1,5% da massa. Revisão corrigiu fundos brancos/névoa, orientação dos quadros deitado de frente (cabeça em primeiro plano, pernas ocultas), poses de queda e recorte retangular de cabelo em lift-r00-c04. Seleção curada dessas poses tem prioridade sobre IoU: silhueta numericamente perfeita não garante anatomia/cabelo corretos. Tools/check_koh_action_hd.py confirma fontes, aliases, dimensões, transparência, GIFs e hashes PNG/JSON da locomação instalada. Final: 150 presentes, 257 posições +26 vazias, zero haze;149/150 IoU>=0.80, mínimo0.794 em sleep-r02-c07 (pose lateral revisada), média0.865; ZIP CRC válido. final-validation.json e editor-check.json preservam evidência. Unity recompile sem erros, Console atual0erros/0avisos em2026-12-02T03:02:33Z; erros históricos não são falhas desta tarefa. Nenhum Play/saves/buildWebGL.

Arte separada, sem Assets ou C# alterados; loaders nativos precisam adaptação antes de integrar ações HD. Compactos <=4096 por eixo; master lift9728 é arquivo de edição. Documentação KohRedesignedLocomotion/README e CODE_INDEX atualizados. Grafo consultado (snapshot1523dc5 antigo), sem refatoração C# para reindexar. Resultado: Koh-HD-Actions.zip inclui folhas, prompts, GIFs e relatórios; a locomoção já instalada permanece byte-idêntica.

## 2026-12-02 — Kewne HD reduzido: preparação; imagegen sem cota

Lidos handoff/README-GPT e índice, consultado Graphify. Preparado ArtExperiments/KewneHDBase/ExperimentalReduced-v1 com subconjunto nativo12células (vistas0/2/4, fases0/2/4/6), referências smooth/parts/outline por vista, manifest SHA e roteiro/prompt. Tools/build_kewne_reduced_hd.py prepara referências e monta/mede registros uniformes usando o checker koh_hd_base com grade/subfonte de12células; não apresenta células restantes como HD geradas. Ferramenta prepare executada; assemble ainda não executado por falta de arte. CODE_INDEX regenerado. Imagegen integrado falhou na primeira geração paralela com HTTP429 usage_limit_reached, janela1440min, retry inicial5540s. Nenhum PNG HD produzido; diretórios Generated/Prompts vazios, prompt base persistido no README. Não mudar para API/CLI sem autorização. Nenhum Assets/C# ou arte instalada alterado. Console atual0erros/0avisos, compilationFailedfalse em2026-12-02T12:12:21Z. Próximo: gerar os três frames0 com guias, depois fases2/4/6 com identidadeHD porvista, montar e corrigir silhuetas, revisar GIF e entregar arte.

## 2026-12-02 — Armas de mão Koh HD: referências preparadas, imagegen sem cota

Pedido de criar armas HD investigado pelo CODE_INDEX/Graphify (snapshotantigo1523dc5), extração e KohSpriteView atuais. Escopo12espadas+9cajados:105células direcionais e900poses animadas de cajados;391imagens RGBA únicas. Novo Tools/prepare_koh_weapons_hd.py gera só referências nearest/Scale2x8 e manifest/aliases/handOffset/behind/SHA em ArtExperiments/KohWeaponsHD/Guided-v1, preservando metadados byte-idênticos. README explica fonteNTSC/table, pivôs/PPU/guards e próxima geração por arma/vista. Não incluir escudos neste pedido. Primeira tentativa imagegen com espada01frontal retornou HTTP429usage_limit_reached, retry inicial3764s; nenhum HD gerado ou instalado. Prompt persistido em Prompts/sword01-front-blocked.json. Assets/C# e versões originais/instaladas intactos. CompileEditor passou0erros; semPlay/saves. CODE_INDEX atualizado. Próximo: quando cota disponível gerar os391canônicos guiados, registrar/validar encaixe real; aliases exatos e Classic preservados. Não usar APICLI alternativa sem autorização.

## 2026-12-02 — Gato/pássaro HD: imagegen sem cota

Índice/handoff/Graphify consultados; grafo antigo não possui os scripts recentes, fontes locais conferidas. TownCatAndBirds e TownTreeBirds usam mesmo atlas Town/Critters/CatBird e mesmas8poses de pássaro; gato5poses laterais (andar3/agachar/salto). Preparado ArtExperiments/CatBirdHD/Guided-v1 com13recortes nativos nearest16x, manifest/SHA/retângulos, README/roteiro. Tentativa imagegen estudo das2identidades recusada HTTP429usage_limit_reached, retry inicial3625s. Prompt persistido; zeroarteHD/nãoinstalado; não apresentar referências ampliadas como resultadoHD. Nenhum Assets/C# alterado. Unity compileup-to-date, Console atual0erros/0avisos em2026-12-02T12:43:39Z, semPlay. Próximo: gerar2identidades e13poses pelo imagegen após cota, validar continuidade/pivôs, entregar arte e adaptar recortes/PPU apenas se integrar.

## 2026-12-02 — Vasos, Fortune, banho, ginásio e portões HD: preparação parcial

Pedido de seis grupos registrado em ArtExperiments/TownExtraObjectsHD/Guided-v1/README.md/source-inventory.json, fontes nativas PNG/hash/refs e prompt. Índice/handoff/Graphify consultados (grafo antigo); HomeBathRoom usa3atlas Bath próprios, Gym usa GymBarbell e modelos GymEmblem/GymDumbbell, Fortune tem overlays HD anteriores e bola separada via grounditem, torre usa Entrance/TowerEntranceDoor +TownGateDoor. Vasos/portão externo de madeira ainda precisam identificação exata de UV/faces; não afirmar inventário completo ou coberturatotal. Tentativa imagegen no primeiro atlas de banho recusada HTTP429usage_limit_reached (retry3510s). ZeroHDnovo,zeroAssets/C#modificados. Próximo: concluir mapping/reverHDanterior, gerar por recorte UV e integrar Redesigned respeitando streamingClaude, validar GPU isolado. Compilação atualup-to-date/Console0erros0avisos em2026-12-02T12:45:57Z; semPlay/saves.

## 2026-12-02 — Koh HD caminhada/corrida: continuidade e trepidação corrigidas

Usuário reportou cabelo morfando e tremor entre quadros. Inspeção das poses confirmou âncora do cabelo variando até5,5pxX/17,81pxY no runtime192 e desenhos de cabeça independentes; análise do clock/pivôs não mostrou avanço duplo (guard uma vez por frame, gap0.07s preservado). Grafo remoto1523dc5 consultado; graph_explorer confirmou código local. Nenhuma alteração de C#/shader/runtime clock foi necessária.

Imagegen integrado voltou após reset; refeitos80quadros (dez tiras5vistasxwalk/run) tomando idle aprovado porvista como identidade invariável para mechas/topete/ponytail/rosto. Todas8fases/ciclo preservadas. Tira walk-r2 recebeu correção de alpha via imagegen. Novo Tools/stabilize_koh_gait_hd.py registra uniformemente por realces do cabelo, aplica um deslocamento de apoio comum ao ciclo e gera48espelhos:128células de movimento;8idles byte-idênticos. Sem distorção não uniforme, recorte de alpha guiado, substituição por quatro desenhos ou alterações de cadência. Instalado apenas Resources/Reimagined/Tower/KohLocomotion.png3264x1536; JSON192/PPU144/pivot96,33/taxas8,10 e Classic/metas/ações especiais preservados. Backup em ArtExperiments/KohHDBase/Stability-v1/Before e ~/edits/orig/KohGaitStability-20261202. AssetSHA54535a3037f253e85ec3f69fe1f547602128e95536e0fab267fcb89735c7dfea.

Resultado técnico:10ciclos com amplitude da âncora X<=1,5px/Y<=1,02px, proxy de altura do cabelo<=2px; todos128slots têm8poses distintas/ciclo, zero haze, idle/native/metas/JSON intactos (offline-result.json). Essas métricas não provam cada detalhe pixel-idêntico nem repetem a validação IoUnativa anterior. Contato/GIFs revisados. Validation/KohHD/Stability/Validate.cs passou544seleções/4trocas/128fasesdistintas/294912pixelsdos8idles/8equipamentos; boundsGPUmedidos sem impor silhueta antiga. Render.cs capturou48vistasClassic/HD com KohSpriteView real e foi inspecionado. Recompilecompleto0erros e Consoleatuais0erros0avisos em2026-12-02T14:34:31Z; erros históricos não apagados. Sem Play/saves/buildWebGL. README/Documentation/KohRedesignedLocomotion e CODE_INDEX atualizados; FullSheet-v1 documentado como versão anterior. Prompts/fontes/Frames/GIFs e relatório em Stability-v1. Pendências anteriores Kewne/armas/gato/objetos da cidade continuam abertas; não foram geradas nesta correção.

## 2026-12-02 — CatBird HD e Kewne reduzido (Codex)
CatBird:13poses criadas por imagegen, atlas8x1176x1200 instalado apenas Reimagined. TownCatAndBirds/TownTreeBirds escalam UV/PPU e liberam/recriam sprites em AssetMode.Changed sem alterar índices/estado/cadência. FonteClassic preservada. Fixture EditMode (callbacks explícitos pois MonoBehaviours não entram automaticamente em OnEnable no eval) PASS13+8crops,3swaps,12seleções, dimensão mundo igual; GPU em Validation/TownCatBirdHD/gpu-comparison.png. Nenhum Play/save. Console sem novas entradas após correção de cleanup do preview; erros Beldo anteriores permanecem separados. GraphifyCLI falhou uv trampoline; MCPsnapshot antigo consultado. Ferramenta Tools/pack_cat_bird_hd.py.
Kewne ExperimentalReduced-v1:12poses3vistas4fases imagegen guiado por README-GPT/smooth/parts/outline;3retries de cauda/asas, IoUmin.828mean.923,12/12>=.8; PNG2048x1536 e GIF separados. Ferramenta build_kewne_reduced_hd.py apenas registro uniforme/packing. Nenhuma instalação/substituição do Kewne atual. Prompts/fontes e relatórios preservados.

## 2026-12-02 — Armas Koh e objetos adicionais HD (Codex)
Armas:391canons imagegen em30atlas4x (105static/900motion). Um lote21poses refeitas individualmente após grid incorreto; crop técnico elimina vizinhos, escala uniforme/registro sem desenhar. KohSpriteView virou partial com helperEquipmentHD e hooks mínimos: Sprite.Create pivôs NORMALIZADOS (.5,11/64 ou.5,.5), PPU192, offsets ebehind nativos intactos; carrega offsets antes da seleçãoHD e divide pivôpixelHD por4 no encaixe. Cache de falhas evita Resources porframe, Ready reinicia banco. Classic+55escudos intocados. Fixture105+900+105+55 PASS;48GPU usando body+equipment reais em8direções conferidas. Câmera de preview foi ajustada para incluir os pés (offsetAwake-.55); não houve correção do corpo nesta tarefa. Novas armasResources, migraçãoWebGL futura podeusarReady; blobsClaude preexistentes preservados.
Extras:38overlays imagegen,30vasos/estilhaços,3banhos/62crops,4gym/portaferro. DecorPots agoraAssetMode/cacheestilo/pivôPPU; shards respeitam ToNearest NPOT original e trocam semrecolocarcollidercarregado. NativeSizedSpriteBinding gerencia sprites inteiros/estilo/Ready/dispose,semUpdate. HomeBathRoom sóatlasHD bilinear, UVdata continua nativo e premul blendmantido. Entrance aplica DoorHD ao materialclonado e trocaestilo; GymBarbell PPU proportional64px e binding,meshUVintacto. Fortune6propsmateriais jáHD comprovados,3bases arquitetura não incluídas. Fontes17hashes intocadas.
Portão madeira só localizado apósprintdousuário: sul62..65,119 (nãoportaferro64,25); page10clut30723 UVtop[160,192,224,256],16triângulos. ArteHDmesmadesenho, alpha cleanupviaimagegen. Novoatlas4x sópatch portão; blobDXT5gzip bottom-up feito peloencodercompartilhado,1manifestentry e2Catalogbindingsmin/max. Nãoalteroublobsanteriores. install_wooden_city_gate_hd.py reproduzarte/blob, Gate.cs validaCatalog/loadresolução/geometria eGPU.
Validation/TownExtraObjectsHD PASS24potcases/96swaps/6baths/6gym/2doors e14shardframes mantendoobjetoheld; banhos3Classic/HDGPUconferidos; portãoGPUconferido. Compilação semerros; Consolezeroerros/warnings ao final (NREBeldoanterioresdePlayregistrados, semnovasentradasnosfixtures). SemPlay/save/PlayerPrefs; WebGLbuildnãoexecutado. Índicerefeito; graphify . falha uvtrampoline, MCPsnapshotantigo consultado antesdeinvestigar; novoPluginGraphifyficouindisponível. BackupsValidation/.../Before e~/edits/orig/TownExtraObjectsHD-20261202.

## 2026-12-02 - Arvore da cidade HD (Codex)
Referencia fornecida pelo usuario: codex-clipboard-0807eb2c-115b-4fb9-8670-23c958d70e63.png. Mapeamento confirmado pelo OBJ town_min: copa page_12_clut_32388 e tronco page_12_clut_32389, extraidos pelas 26 arvores de Tools/build_town_vegetation.py. Duas texturas imagegen novas preservam verde oliva/amarelado e casca dourada; fontes/referencias/prompts em ArtExperiments/TownTreeHD/Guided-v1. Assets em Resources/Reimagined/Town/Vegetation/TreeLeaves.png e TreeBark.png.
TownNaturalVegetation usa material exclusivo para copa de arvores, preserva materiais dos arbustos e fallback sem textura. TownNaturalTreeMesh amplia verticalmente os lobos da copa e acrescenta topo menor para aproximar a silhueta da referencia (adaptacao artistica, nao geometria extraida). TownNaturalSurface tem _TreeProjection default0; so folhasHD usam blending triplanar para remover esticamento lateral das UVs antigas. Tronco/raizes/colisoes/placements/Classic intactos; vento existente mantido. Backups em Validation/TownTreeHD/Before.
Unity fora Play: Validate.cs passou10batches copa,10tronco,20arbustos, guardaClassic e2rendersGPU. tree-gpu-v2.png inspecionado; shader sem erros. Recompile passou; Console0erros,1aviso preexistente CS0219 TowerGameController.Floor.cs:255. Nao houve gameplay/save nem buildWebGL. CODE_INDEX regenerado; Graphify query/update tentados e falharam no uvtrampoline, sem alterar o grafo.

## 2026-12-02 - Retratos HD dos monstros e Koh na tela de stats (Codex)
Criados via imagegen embutido144retratos,132monstros/generos e12Koh. Referencias eposes sao dos144PNG em Sprites/Portraits/ADStateDisplay; hashes preservados em batches.json. Fontes/prompts/exemplos em ArtExperiments/StatusPortraitsHD/Guided-v1. Ferramenta Tools/build_status_portraits_hd.py prepara12guias3x4 e recorta/empacota tecnicamente256x256, sem desenhar arte. Novos147PNG em Resources/Reimagined/Tower:144StatusPortraits, KohStatusFaces1280x512 e2aliasesfrog. UIbilinear/clamp/sem mip; compressaoHQ eWebGLDXT5.
MonsterStatusPortraitCatalog.cs mantém oarrayserializado eClassic, emRedesigned usa AssetMode.Load(Tower/StatusPortraits/native.name) comcachedHD/fallbacknativo. Inventory.cs escolheKohStatusFacesTexture comcacheexistente limpo na troca deestilo e fallbackserialized; UV5x2 eKohStatusFace inalterados. Osretratos defamiliares tambemservem aoresultadofusão. Estados Kohextras(cursed/sealed) mantidoscomoartesindividuais; nao altera regrasdeestado.
ValidadoforaPlay: Validate.cs PASS141slotsx4estilos=564consultas,144arquivosimportados256²,10cropsKoh; Render.cs GPU144retratos+10crops, alfa inspeccionado em imported-gpu-on-panel.png. RGBinvisivelpodesermulticoloridopelacolourbleed, nao sao pixelsvisiveis; composicao confirmaalpha. Compilacao0erros; Console0erros/1avisoCS0219preexistente Floor.cs255. Semgameplay, saves oubuildWebGL. Backups Validation/StatusPortraitsHD/Before; indice regenerado. Graphify query/update falham uvtrampoline, grafo nao atualizado.

## 2026-12-02 - Objetos restantes HD, portas e escudos (Codex)
Auditoria de rotas ativas, considerando PNGs e blobs:1381overlays interiores e178keysfachadas/332mappings completos;46groundmedia existem;1148capturasdebug excluidas. Lacunasconfirmadas:12portas e14familiasescudos(70views); detalhes ativosrevistosincluemChappy,meat,rochasVolcano/Glacier ebatentesentrada. Nao afirma varreduravisual de todaarea: escopoDocumentado em ArtExperiments/ObjectHDCompletion/Guided-v1/README.md/audit-final.json.
Criadasartes imagegen guiadas12portas e70viewsescudos; depoispreferidas5portasaceitas doowner (_Redesigned assets/town/Doors), inclusiveFortune3furos; Selfi/Rhodes melhorada separadamente. NovosPNGReimaginedTown/Retail/Doors512x1024 eTower/KohWeaponsHD/Shield01..11,CustomShield01..03(1280x256PPU192). CacheHD expandido emKohSpriteView.EquipmentHD, customfallbackretail. TownHouseDoor.BindFacadeArt atualizaMaterialPropertyBlock porestilo mantendohinge/collider. RetailTown vincula paths. Depois feedback owner: escudoHD maisperto antebraco(offsets0..4pxnative espelhados,-1Y) eforegroundoct2/3/4(direita,baixo-direita,baixo), preservaClassic/armas/visibilidadecorrida.
Chappy176x224plushHD interpretado apartir11x14 original, normalizaPPUcache eNativeSizedSpriteBinding. CarneHDrefinada Items/meat eMedia/Reimagined/GroundItems/mea,aliasmantido. RochasRock/Ice1024 egeometriagelo comtampasafuniladas, Classicinalterado. GlacierIceArtView preservaprefabretailcasofuturo; catalogoatualnaotem52, adaptertestadosintetico; rotaCreateIceViewreal fallbackvalidada. ItemEffectsIceRocktambemadotaHD comgroundcorrection. EntranceStone512x1024 etrocaestilocached. Semblobs/manifestsalterados.
Validation/ObjectHDCompletion:ValidatePASS280shieldposes/48doorchanges/4Chappybounds;ShieldPlacementPASS3808poses,378frontorder,1904Classicanchors,1792runninghidden;48GPUequippedfinalinspecionados;ExtraObjectsPASSspawnsreaisChappy/Glacierfloor0,carne eStone;Iceadapter4swaps;cenasrochas4GPUshader0erro. Native16hashesinalterados. Compile0erros,Console0erros/1CS0219Floor.cs preexistente. SemPlay/save/buildWebGL. Arte/prompts/PNG/backups/CLI emREADME. CODE_INDEXregenerado;GraphifyCLIuvtrampoline falha, MCPrestaurado usouquerymasindiceNov20stale. PreservadasedicoesClaudeconcorrentes.


## 2026-12-02 — Auditoria adicional de cobertura HD
Relatorio Documentation/RemainingHD-Audit-20261202.md confirma fundos/portal/efeitos de entrada, selo/flashbacks Beldo e cobertor do prologo sem overlays; separa alternativas streamed e piras procedurais. Somente auditoria/documentacao, sem C#/arte alterada ou Play/WebGL. Lacunas adicionadas ao HANDOFF.


## 2026-12-02 — Miru piscina HD mais infantil
Substituido somente Reimagined/Town/Residents/Retail/pool_miru.png por15poses imagegen comrosto maisinfantil ebracos/pernas semdefinicaomuscular. ArtExperiments/Resident_pool_miruHD/Childlike-v2 contem fonte,backup,preview evalidacao. Atlas3456x864,15cels432,pivos/clips/timingJSON intocados;packing preserva centro/base anterior porframe. Preview15poses inspecionada. NenhumC# alterado;Editor emPlay,semconduzirpartida/validacaogameplay.


## 2026-12-02 — Kiku infantil e idle da senhora da piscina
Kiku:15poses imagegen maisinfantis em Reimagined/Town/Residents/Retail/pool_kiku.png;atlas3456x864,JSON/timing/pes preservados;ArtExperiments/Resident_pool_kikuHD/Childlike-v2. Senhora:pool_baba.png/json recebe9cels extras(apenasidle),24total,3456x1296;corpo fixo eaceno decabeca. Caminhada e15cels anteriores byte-identicos,Classicintocado;IdleNod-v2 incluiGIF,fonte,backup evalidacao. Previews inspecionadas,zeroalteracoesC#,semtestePlay poisEditor emPlay.


## 2026-12-02 — Mulher de maio na piscina
RetailResidentBanks.pool_woman agora usa alias pool_narder;HasHdResidentArt reconhece variante. Adicionadas21poses HD demaio rosa,semavental/sapatos,preservandoidentidade,altura,pivos eclipes. Banco narder comumintacto. Aliasnative eJSON sao copiasexatas denarder,nao ummaio extraido;mudancaartisticaHD solicitadapelo dono. ArtExperiments/Resident_pool_narderHD/Swimsuit-v1 guarda fonte,backup,preview evalidacao. UnityrecompilePASS semerros,indice atualizado;semPlay/save.


## 2026-12-02 — 49 imagens HD restantes do HANDOFF
ImageGen guiado pelos49originais:26backdrops512,18flashbacksBeldo512,portal1024(motivoHDbackdrop02),glow1024,titulo2112x864,selo768,cobertor352x256. Instalador Tools/install_handoff_remaining_hd.py;arte/fontes/prompts/hashes/previews em ArtExperiments/HandoffRemainingHD/Guided-v1. Todos49hashes nativos intactos;blobsstreaming semalteracao.
Integracao:HDcaminhosAssetMode existentes,PPUglow proporcional,PPUcobertor768 preservabounds,refresh portal/titulo/glow emAssetModeChanged ebilinearHD emBeldo/prewarm/backdrop. Alteracoes pontuais verificadas contra5backups deC#. Corrigido encodingBOM introduzido durante edicao;compilacao finalsemfalha,Console0erros/1avisoCS0219 preexistente emFloor.cs255 naquele momento.
Auditoria anterior desatualizada quanto aos fundos:haagora umfractalJuliaHD ativo noRedesigned. Mantido intacto;26texturasHD sao alternativas disponibilizadas,não substituem oefeito corrente.
Validacao:manifest/hashes49econtatooffline inspecionados. Fixture Validate.cs chegou ao serialize final aposassertions49x4+PPU/bounds;falhou porVector3 Newtonsoft. Corrigida parafloatarrays;tentativas seguintesNoPlaybloqueadas poisowner voltouPlay. Render.cs preparado para98GPUrenders econtatosClassic/HD. AguardandoEditorforaPlay;nenhuma partida conduzida/save. Proximo:rodarValidate/Render,inspecionar resultados eencerrarpendencia.


## 2026-12-02 — Ran, town children, seller and ground contact

Replaced 63 Redesigned Ran/Miru/Kiku cels through ImageGen, repacked whole cels with one scale per view and constant head-top alignment (no head patch compositing). Native banks preserved. The production sources and three compressed blobs are updated in Validation/HdMove/Originals and StreamingAssets/HdArt/Town/Residents/Retail. Ran idle holds a single cel per direction. T-shirt stall selects Oyaji action_00 and retains it on style reload.

RetailTownResidentSpriteView configures ActorGroundShadow.SoftContactOnly: a soft contact disc replaces the full planar billboard silhouette for residents; their pivot uses the actor ground anchor even with large transparent margins. The attempted explicit shadow sampler was removed after the previous shader also passed an isolated alpha test; it was not established as the original root cause. Final GPU output inspected in Validation/ActorShadowFix/ran-hd-shadow-repro.png. Concurrent shadow property caching retained.

Fountain children use NPCController circular patrol: same center (64,72), radius8 with collision-aware radius selection down to6.5, .8rad separation, .28rad/s, surface projection through RetailTownActorPosition. Spawns Miru beside Kiku; shared child dialogue. Bounded steps, normalized direction and phase retention avoid jumps after blocking and high-FPS stops. Validation/TownAnimationFixes:84 HD frames,16 mode refreshes,18000 patrol ticks at30/60/240fps (radius error<.00001, separation .8), correct ground height and held seller pose. TshirtStallHD fixture passes. Circle simulation uses representative obstacles, not every authored town construction variant; full town visual lap remains a gameplay check. No Play Mode or save writes.

Unity compilation passes, current Console0errors/1warning. Removed stale Destroy(material) from TrapEffects finally after concurrent migration to cached _trapLineMaterial caused CS0103. CODE_INDEX regenerated. Graphify CLI remains unavailable (uv trampoline failed to canonicalize script path).

Also completed the previous49-overlay validation outside Play:49 native hashes,196 style loads, original glow/blanket world bounds,98 GPU captures. Evidence Validation/HandoffRemainingHD; current procedural fractal remains active.


## 2026-12-02 — Enemy and Koh minimap markers

TowerGameController.MiniMap.cs now draws live visible enemies red and Koh bright green in both art modes and all minimap sizes. Without Monster Loupe, requires camera frustum intersection of the enemy cell body, tower passage sight from Koh, no active invisibility and no arrival orbit. Monster Loupe uses existing floor-scoped _seeMonsters flag and bypasses these visibility restrictions; dead/missing/inactive actors remain excluded. No persistent discovery of moving enemies; their current cell is evaluated every repaint. Uses cached plane array and value-type Bounds, no renderer/component scans. ResetMinimap already clears the loupe flag on floor changes.

Unity compile PASS; current Console0errors/1warning. Validation/MinimapEnemies/Validate.cs passed8 isolated checks (visible, wall, offscreen, loupe, dead, inactive, no camera). No Play or saves. Graphify query attempted, failed uv trampoline.


## 2026-12-02 — Random retail floor loot restored

Cause: TowerFloorManager.BuildFromRetail creates an empty CoreDungeon and copies geometry/rooms but never populates floor items. BuildManagedTowerFloor previously only supplemented existing items with equipment, so all random retail floors missed base loot. Added TowerItemTrapManager.PopulateRetailFloorItems before equipment supplementation. Source dungeon/level/spawn.c populate_floor_item_records: one-room floor slot_limit=8+(rng&7), other floors=roomCount/2+(rng&3). Extra ItemRoom positions from retail generator receive items too. Fixed layouts/tutorial/Beldo and fallback core-generated loot remain unchanged. Existing fallback item-type/rarity tables remain provisional; this restores item count/placement and does not claim full retail weighted item selection.

Unity compile PASS; Validation/SingleRoomLoot/Validate.cs PASS400 random layouts,200 forced one-room-count cases/200 multiroom, one-room counts8..15 with histogram26/25/24/24/26/25/25/25. All items resolve through cell map, walkable cells, no elevator overlap. The rare natural single-room layout lottery was not reproduced in the400 sequential seeds, so the count branch was explicitly forced for coverage. No Play/saves. Graphify CLI query failed uv trampoline.


## 2026-12-02 — Patty complete rear heads and stability pass

Repaired Redesigned rear cels14..20 and31..34 with ImageGen, using existing sheet as identity/pose guide. Whole cels replace earlier pasted/vertically warped head-and-neck repairs; no further head compositing. Packed source Validation/HdMove/Originals/Town/Residents/Retail/paty.png and rebuilt production StreamingAssets/HdArt/Town/Residents/Retail/paty.dxt5z via shared encoder (bottom-up). JSON under Resources/Reimagined recalibrates27 ordinary walk/idle cels to297/160 world height and aligns their lowest foot row to pivot. Back idle holds neutral17, preventing idle head morph; walk/gesture timing retained. Remaining25 art cels pixel-identical, Classic untouched.

Validation/PattyHeadRepair contains before source/blob/JSON, generated reference/output, reproducible Pack.py, alpha-margin measurements(min25px at top), after-contact and calibrated walk-preview.gif. Editor Validate.cs passed36 slices from actual DXT5 blob,27 height/foot anchors; compilePASS/currentConsole0errors before reload. Does not claim frame-pixel identical heads during walking: new complete cels reduce variation, scale/ground jitter calibrated. No Play/saves or live-running cache replacement; next load uses updated blob. Old lift/stabilize tools should not be rerun on repaired art.

## 2026-12-02 — Koh HD action banks (Codex)

Installed the six compact 3x normal-costume action atlases from ArtExperiments/KohActionsHD/Guided-v1/Sheets under Resources/Reimagined/Tower/KohActionsHD. KohSpriteView.ActionsHD.cs resolves per-cell sprites with AssetMode.Load<Texture2D>, multiplies native cell size and PPU by three, preserves normalized native pivots, and transfers native sole clearances where available. Classic continues to display its existing original sprite arrays. Hooks select HD attack, dining, lift/push, sleep, hit, and egg-warming cells without changing native timings or locomotion.

The same resolver is hooked for bath, swimming, swimsuit, bag, and AuraBike rider banks; these return to their native frames until matching 3x atlases are installed. TowerGameController.Summoning.cs forwards pull/close bank indices for the bag pose. Import and isolated EditMode fixtures are in Validation/KohActionsHD/Import.cs and Validate.cs; Integration.md records the path/layout contract. Generated texture import settings use Default texture type, alpha transparency, no mipmaps, bilinear filtering, and uncompressed source data. CODE_INDEX regenerated.

No Unity import, compilation, EditMode fixture, or Play validation was performed here. The Graphify query failed with uv trampoline failed to canonicalize script path. Root owns Unity validation; after installing the remaining five banks, inspect swimming waterline masking and the bag pivot/size.


## 2026-12-02 — Koh pending HD pose sheets completed and integrated

Integrated six previously generated actions (attack,dining,lift,sleep,hit,warming) and generated147 unique extra drawings across57 small ImageGen strips: bath2,swimming35,swimsuit85;bag/rider25unique (aliases retain32cells). ArtExperiments/KohExtraSheetsHD/Guided-v1 andKohBagBikeHD/Guided-v1 preserve Sources/References/Generated/GeneratedRaw/Prompts/Frames/Sheets. Cleaned low-alpha noise with Tools/clean_koh_extra_alpha.py; technical assembly via existing builders. Tools/install_koh_extra_banks_hd.py installs5compact3x PNGs alongside6actions in Resources/Reimagined/Tower/KohActionsHD. No native sources, timings or normal Koh locomotion overwritten.

KohSpriteView.ActionsHD.cs loads/caches Sprite cells using AssetMode, native pivots and PPU×3, preserving native sole clearance. Hooks in KohSpriteView.cs cover all11banks;Summoning passes phase/frame index for bag lookup. Bath stores native sprite and resolves style on presentation; Classic falls back to native arrays. Swimming head-only mask replicated in installer; neck position fixed for HDcell/PPU. Bag pivot corrected from mistaken top-left60.5 to bottom-left3.5;native crop(13,1.5) maps tocell(32,3.5).

Editor Import/ValidatePASS11banks441cells,55GPU samples in Validation/KohActionsHD (gpu-contact-gray.png composed over neutral background), compilePASS/currentConsole0errors1warning.6actionsource hashes plus3extras native source hashes unchanged; bag/rider regenerated PNG encoding changed, but all per-cel RGBA hashes match prepared originals. Extra assembly ready122/122+25/25,no missing jobs.12extras under IoU.80(min.733) retained after contact review; original action set retains previously documented.794 exception. These are guided redraws, not perfect silhouette identity. Full owner gameplay not driven; attack equipment overlap and scene waterline remain visual checks.

Graphify CLI unavailable(uv trampoline); reconnected MCP search resolved KohSpriteView in tecbravin/azure-dreams-reimagined graph commit1523dc58 (older than changed working files). CODE_INDEX regenerated.


## 2026-12-02 — Koh native return ascent pose and HD

Recovered return_magic_frames0x800DD0F8 (DUNGEON.BIN0xF7898:56,55,54,55,56,57,58,57), bank0x4DB800 groups54..58,30cels/6perview with2,4,12,2,2,2ticks. New Tools/extract_koh_return_pose.py and pack_koh_return_pose_hd.py, art/references/prompts/backups in ArtExperiments/KohReturnPoseHD/Guided-v1. Nativeatlas Resources/Tower/KohReturnPose.png; HD3x Resources/Reimagined/Tower/KohActionsHD/return.png. Earlier “0x24 pose” shorthand is not an animation group identifier; actual sequence confirmed from update_return_magic_ascent.c.

New KohSpriteView.ReturnPose.cs, restricted PresentBody/equipment/cleanup hooks and ReturnMagic tick/release hooks. Pose begins at circle completion before the departure ghost copies body; original frame timings, octant mirroring and Classic/HD fallback retained. Equipment hidden during pose. ReturnMagic ghost keeps following current source sprite. Does not change all ordinary item-use handlers.

Editor Validate960checks across8directions/30ticks/4stylepasses andresetPASS, compilePASS0errors1existingwarning. Contact inspected after fixing wrong crouched interpretation and grey matte; IoUmean.791/min.686 disclosed, not exact silhouette. No owner Play/saves; full visual return remains gameplay check. See art README and Validation/KohReturnPose.

## 2026-12-02 — Atendente das rebatidas junto ao balcão
- SetupArcade posiciona o atendente de Interior_2a_arcade_2 em (14.5,0,10.85), 0.35 tile mais perto da borda traseira do balcão vermelho (Z=11), olhando para +Z (baixo na tela). ActorLocomotionView recebe a mesma direção. Ambos os estilos; sala das toupeiras preservada. Posição é ajuste visual solicitado, não valor extraído.
- Compilação Unity PASS sem erros. Editor estava em Play; não controlada a partida nem executado teste visual na sessão do proprietário. Conferir ao reentrar na sala. Backup Validation/BattingAttendant/Arcade-before.cs.txt.

## 2026-12-02 — Centralizar atendente das toupeiras
- Catálogo Interior_09_arcade_1/arcade_attendant: célula(11,14), centro do balcão amarelo x10..13. SetupArcade aproxima +0.35Z para(11.5,0,14.85), orienta raiz e ActorLocomotionView para +Z/baixo na tela. Ajuste solicitado; preserva rebatidas. CompilePASS. Sem teste visual em partida.

## 2026-12-02 — Ginásio: folga da roda e Kim maior
- SetupGym desloca GymEmblem +1.25Z (baixo na tela), centro(14,1.5,10.75). Raio horizontal máximo do mesh nativo conferido offline: a roda permanece à frente da parede Z=9 ao girar. Mantidos rotação/altura/texturas.
- TownResidentPlacementCatalog: gym_kim_big de célula(10,12) para(12,12), 2tiles para esquerda da tela/+X, fora do cilindro em(9.75,11.5). Kim menor e origem do minigame preservados. Ajustes visuais solicitados, não valores retail. Ambos estilos.
- Unity compilePASS sem erros; sem conduzir partida ou confirmar visual no Play. Próximo: conferir ao reentrar no ginásio.

## 2026-12-02 — Koh AuraBike: cabeça estável nas diagonais para baixo
- ImageGen corrigiu o ângulo do rosto/cabelo do par diagonal; registro técnico reaproveita uma única cabeça nas duas fases com deslocamento vertical de3pixelsHD/1pixelnativo. Sem rotação/morph de cabelo. Alterados apenas índices2,3 e aliases6,7 em Reimagined/Tower/KohActionsHD/rider.png. Os12outros cels e corpos abaixo da junção da cabeça são idênticos byteapixel. Classic e timings intactos.
- Fontes/master/compact e manifest approvedLocomotionReuse sincronizados; futuras montagens preservam os dois frames em ArtExperiments/KohBagBikeHD/HeadStable-v2. Prompt, raw, backup, contact, comparison.gif e validation.json nessa pasta.
- OfflinePASS:2304x576,12cels preservados, aliases idênticos, cabeça idêntica compensando3px. Prévia visual inspecionada. Unity compile up_to_date; sem conduzir Play; conferir montado em partida.

## 2026-12-02 — Remoção completa do poço abaixo da Fortune Teller
- TowerGameController.HalWell.cs antes preservava todos os triângulos Y=0, incluindo a base de pedra do poço(26,88). Agora retira toda a área x25..27/z87..89 e recompõe quatro tiles de grama com geometria/UV/material do tile nativo adjacente(27..28,87..88). Aplica aos dois estilos; ApplyTownGroundDetail posterior seleciona overlay HD normalmente. Sem alterar arquivo-fonte ou mesh compartilhada.
- Retira prop circular(26,88) e repõe9amostras de chão0. Sem superfícies de parede/ponte nessa área no catálogo nativo.
- Validação isolada semPlay:120triângulos importados removidos,8degrama repostos,0restantes,patch centrado(26,0,88),9amostras,segunda chamada idempotente. OBJ bruto tem128faces incluindo8degeneradas descartadas peloimporter; primeira assertion pressupôs128 e foi corrigida conforme malha real. Validation/HalWell/result.json eBefore.cs.txt. UnitycompilePASS. Sem conferir visual em partida.

## 2026-12-02 — Roost perto das ervas
- RoostFieldCell em TowerGameController.Roost.cs de(80,101) para(80,105),4tiles abaixo/+Z, logo acima das linhas de ervas Z107..111. Mantém altura/procura por célula aberta, condição da quest, diálogo e entregas. Ajuste solicitado em ambos modos; compilePASS, sem teste visual em partida.

## 2026-12-03 — Flores brancas sem colisão
- Tools/build_town_stone_walls.py agora inclui page_8_clut_29710 nas flores decorativas. O catálogo town_stone_walls.json foi regenerado:10amostras sob as flores brancas passam da altura da folhagem para chão0, impedindo bloqueio pela grade nativa; nenhuma colisão de parede/ponte/árvore/poço/outro prop alterada. Arte intacta, ambos os modos.
- Validação offlinePASS: surfaces621,steps54,bridge198,props36 idênticos; ground936→946, apenas10novas correções0. Native heights nas10amostras eram maiores que0.65. Evidência/backup Validation/WhiteFlowersCollision. Unityup_to_date; sem conduzir Play. Conferir passagem após recarregar cidade.

## 2026-12-03 — LOP2_WS metadados de cor para WMF
- LOP2_WS.mp4 tinha matrizBT709/fullrange mas primárias/transfer não declaradas. Streamcopy remux escreve VUI H264 e colr MP4:primárias1/transfer1/matriz1/fullrange1, mantendo matriz/faixa existentes. Inferência: primárias/transferBT709 acompanham a matriz já presente; nenhuma conversão de pixels. .meta preservada.
- ffprobePASS320x224/15fps/148.866667s/pc/bt709; hashesSHA256 dos streams decodificados de vídeo e áudio idênticos antes/depois. Backup/resultado Validation/PrologueColor. Reencoder passa a preservar cor/faixa e preencher primárias ausentes pela matriz, prevenindo regressão. SintaxePythonPASS; não reproduzido o prólogo na partida para confirmar avisoWMF.

## 2026-12-03 — Orçamento WebGL lossless

- A build de referência WebGL release usa o perfil Web, IL2CPP OptimizeSize e Brotli. O Unity retornou sucesso, zero erros e dois avisos de shader em TowerNaturalFoliage. A pasta entregue em Validation/WebBuildBudget/Baseline contém 1.216.131.343 bytes em 3.037 arquivos. O .data.br ocupa 447.517.939 bytes, o .wasm.br ocupa 6.907.066, e StreamingAssets ocupa 761.579.203. Os 3.019 arquivos de StreamingAssets coincidem byte a byte com as fontes.
- Dentro de StreamingAssets, os interiores HD ocupam 359.292.706 bytes. O catálogo tem 154 grupos DXT equivalentes e 225 cópias redundantes, com 59.562.695 bytes recuperáveis mantendo os nomes lógicos. O hash compara as cadeias de mipmaps descomprimidas e os grupos exigem formato e dimensões iguais.
- Recompactar os 1.798 blobs canônicos e guardar Brotli q5 só quando menor que o Gzip atual recupera 21.247.349 bytes. Deltas XOR com base fixa por família economizam outros 33.799.263 bytes em 243 das 541 variantes testadas, após considerar o melhor compressor individual e a indicação da base. A reconstrução confirma as mesmas cadeias DXT. A economia combinada estimada é 114.609.307 bytes antes do manifesto de aliases. Ainda faltariam no mínimo 101.522.037 bytes para ficar abaixo de 1 GB decimal.
- Dentro do .data, o BuildReport atribui os maiores volumes de texturas serializadas a cenas de interiores, Tower/Retail HD e atlas RetailActions/Community. Essa contagem é anterior à compressão final. Priorizar referências compartilhadas e fallbacks comprovadamente redundantes e medir o ganho no pacote. A presença de um atlas RetailActions não autoriza remover o Community correspondente sem conferir o spawn de atores.
- Assets/Editor/CloudflareWebBuild.cs força Gzip. Recompactar o .data, .wasm e framework da referência com Gzip nível 6 adicionou 88.476.759 bytes na comparação dos mesmos dados. O empacotamento do menu Cloudflare requer medição própria. Sem alteração nos recursos nem no código, sem partida e sem deploy.
- Relatórios em Validation/WebBuildBudget. A hipótese de streaming pressupõe manter o resultado visual do pipeline atual, inclusive formatos de GPU e mipmaps. O caminho Graphify foi consultado e falhou no launcher uv. A estimativa vem de comparação de bytes e do BuildReport do Unity.

## 2026-12-03 — Deduplicação DXT do WebGL para Unity Play

- WebStreamedTextureDeduplication executa depois do build WebGL. Agrupa blobs por SHA-256 das cadeias DXT, dimensões, formato e mips. A menor cópia comprimida do grupo fica em StreamingAssets/HdArt e aliases.txt mapeia os nomes removidos na saída. Os arquivos-fonte ficam no projeto.
- StreamedTextures carrega a tabela uma vez antes de solicitar os blobs no WebGL. Cada chave lógica mantém nome, cache, eventos e parâmetros de amostragem próprios. O URL pede os bytes da cópia compartilhada. O perfil Brotli continua sendo o perfil usado para Unity Play.
- Teste em cópia fora do Play Mode. 2.023 blobs viraram 1.798 e uma tabela com 27.372 bytes. Os 225 aliases reconstruíram bytes exatos, os demais arquivos são idênticos, três amostras chegaram à GPU e repetir o pós-processador produz o mesmo resultado. Economia líquida de 59.535.323 bytes. A projeção de 1.156.596.020 bytes usa a build anterior como base. Falta medir a próxima exportação completa e verificar o carregamento no navegador publicado.
- Evidência em Validation/WebBuildBudget/Dedup/result.json. Referência local Unity 6000.6 em Build.IPostprocessBuildWithReport.html. O índice agora inclui o script novo.

## 2026-12-03 — Brotli seletivo para texturas WebGL

- O pós-build WebGL chama Tools/repack_webgl_hd_textures.cjs com o Node da instalação do Unity. Depois da deduplicação, cada blob canônico é testado com Brotli q5 e só muda se o resultado com marcador ADBR for menor. Cada substituição passa por comparação byte a byte dos mipmaps. Os arquivos no projeto ficam no formato Gzip.
- O pacote leva o decodificador de fallback Brotli da instalação do Unity como worker local, sob StreamingAssets/HdArt. AzureHdBrotli.jslib transfere o blob e recebe os bytes DXT. StreamedTextures conserva o caminho lógico e os parâmetros de textura e mantém os blobs pré-carregados compactados até o uso.
- Validação em cópia da saída e Unity fora do Play. Dos 1.798 blobs, 1.125 passam a Brotli e 673 continuam em Gzip. O decodificador entregue reconstruiu 1.739.915.216 bytes exatos. A ponte JS passou com heap simulado, três texturas foram carregadas na GPU e uma segunda execução do empacotador pelo Unity preservou o resultado. Console sem erros.
- A economia líquida foi 21.154.924 bytes após 92.425 bytes do worker. A projeção do pacote completo ficou em 1.135.441.096 bytes. Confirmar o tamanho da próxima exportação completa e o carregamento no navegador publicado. Validation/WebBuildBudget/Brotli/result.json.

## 2026-12-03 — Diferenças reversíveis entre atlas no WebGL

- Depois dos aliases e do Brotli seletivo, o empacotador agrupa páginas CLUT de mesma família, dimensões, mips e formato DXT. Cada grupo usa como base um atlas completo. Cada variante vira um XOR com essa base quando o menor entre Gzip e Brotli, incluindo cabeçalho e nome da base, vence o arquivo completo. A verificação reconstrói os bytes antes de aceitar a troca.
- O worker local identifica o cabeçalho ADDX, baixa a base completa, descomprime o XOR e reconstrói os mipmaps antes do upload. Guarda uma base decodificada por vez. Reexportar uma pasta reutilizada copia os blobs-fonte atuais antes de calcular as diferenças, para que um delta antigo não sobreviva à atualização da sua base.
- Foram avaliadas 541 variantes de 229 famílias. As 243 diferenças aceitas usam 92 bases completas. O worker reconstruiu 143.297.416 bytes idênticos, a ponte JS passou com heap simulado e o Unity carregou 3 amostras na GPU fora do Play. A reexportação isolada repetiu os números e o Console ficou sem erros. A economia líquida adicional foi 33.804.319 bytes e o tamanho completo estimado ficou 1.101.636.777 bytes.
- A exportação completa e o Unity Play publicado ainda requerem verificação de tamanho e carregamento. Uma base pode exigir um download adicional no primeiro uso. Evidência em Validation/WebBuildBudget/Delta/result.json.

## 2026-12-03 — Redução de resolução de cenário só no WebGL

- Os 26 fundos PNG 512 px sob Resources/Reimagined/Tower/Retail passaram a Max Size WebGL 256. O fundo fractal procedural do Redesigned não é um PNG distribuído e mantém os parâmetros.
- Depois da deduplicação, o exportador WebGL testa páginas opacas BC1 trilineares de interior e exterior. A variante de 512 px reaproveita a cadeia de mips existente byte a byte. O teste em 640 px equivalentes limita a diferença média de canais a 3/255 e a fração acima de 12/255 a 3,5%. O tamanho de 768 px não comprimiu com mipmaps no teste do Unity e geraria uma cadeia com níveis incompatíveis com S3TC.
- aliases.txt declara os tamanhos físicos e aplica a mesma redução aos aliases compatíveis. O empacotador considera o tamanho ao formar famílias XOR. O Classic, as texturas-fonte e as texturas de personagens, retratos e interface mantêm seus caminhos de origem.
- Saída isolada validada em Validation/WebBuildBudget/Scenery. 492 interiores e 119 exteriores reduzidos. Teste byte a byte em 611 mips reduzidos e 1.187 texturas completas, com 85 aliases vinculados às páginas reduzidas. Amostras A/B na GPU em 384 e 640 px equivalentes, no Editor fora do Play, ficaram em 0,03–1,17/255 de diferença média por canal. O corte real da pasta HdArt foi 147.376.361 bytes após Brotli e XOR. Projeção de 954.260.416 bytes antes do ganho dos fundos. A projeção usa o tamanho da build de referência e ainda precisa ser confirmada pela exportação em andamento.

- Confirmação final da build_43cca6005c29. WebGL release Brotli concluído com zero erros e sete avisos. O tamanho informado pelo BuildReport foi coletado antes do pós-build. O tamanho real no disco foi 947.054.739 bytes, com 1.800 arquivos HD iguais aos do teste isolado e 996 arquivos restantes de StreamingAssets iguais à referência. ZIP de entrega com index.html na raiz e 947.709.537 bytes. Chrome local iniciou o player e solicitou a tabela de aliases e nove arquivos HD. Um teste WebGL2 separado carregou dez níveis de duas amostras BC1 após decodificação no worker. Sem publicação no Unity Play nem verificação em partida. Evidências em build-result.json, archive-result.json e boot-result.json.

## 2026-12-03 — Carregamento WebGL por área, ícones da General Store e cache do navegador

- Removido o pré-carregamento global de interiores, exteriores e monstros do título/cidade. LoadInterior solicita apenas a pasta da sala validada ao iniciar a transição. As malhas do interior e as demais áreas mantêm a solicitação normal dos recursos que usam. Dependências de atlas compartilhados no pacote podem vir junto com a arte da sala. Não há espera adicional no fade.
- O catálogo da General Store registra o arquivo compartilhado de 28 IDs. Os três índices nativos repetidos usam bed, vest e aura_bike em cada modo. A caixa de música continua usando Tower/MusicBox e a cópia HD redundante da loja foi arquivada. Os 57 PNGs e 57 metadados sem referências por GUID foram movidos para Old Files/General Store duplicate icons 2026-12-03. Os scripts de extração e instalação geram somente os ícones canônicos. Os ನಾಲ quatro presentes sem ícone da loja já tinham esse comportamento e os preços, descrições e IDs continuam iguais.
- O perfil Web Brotli ativa o template AzureDreamsPWA. CacheStorage recebe apenas os arquivos leves da casca. O Unity Data Caching e o cache HTTP atendem o conteúdo do player. O worker revalida aliases.txt e o decodificador, preserva requisições Range e limpa os registros legados do escopo. Um teste em Chrome isolado confirmou loader no cache, .data/wasm/arte fora do CacheStorage, revalidação, Range e preservação de outro escopo.
- Unity fora do Play compilou sem erros, resolveu 66 ícones e confirmou cinco chaves finais para cada modo. Prévias de General Store e casa nível 2 carregaram respectivamente 33 e 40 atlas de suas próprias pastas. Dry-run WebGL válido. Evidência em Validation/WebAreaStreaming. A validação não inclui uma nova exportação completa nem a publicação.

## 2026-12-03 — Auditoria dos atlas incorporados no WebGL

- AuditEmbeddedAtlases.cjs leu o UnityWebData/UnityFS de UnityPlay.data.br da build Scenery (440.309.331 bytes) e reencontrou as 4.413 Texture2D do BuildReport, com a mesma soma serializada. Comparando objetos sem o nome, há 419 cópias extras em 277 grupos (119.209.460 bytes serializados). Exemplos fora dos interiores: WandMotion03/06, Kim/KimBig/KimLittle e famílias de water_tiles. Os caminhos lógicos continuam tendo consumidores.
- As 42 cenas de interiores contêm 1.330 atlas com nomes HdArt/Town/InteriorObjects. Os 1.330 hashes dos mipmaps coincidem exatamente com os blobs-fonte do streaming. O total desses objetos é 821.491.384 bytes serializados. Dentro das próprias cenas há 138 cópias extras em 102 grupos, já incluídas nesse total. Blocos UnityFS ocupados somente por esses objetos somam 315.811.135 bytes comprimidos antes do Brotli externo. A redução final do .data.br deve ser medida em nova build A/B.
- Causa provável: TownInteriorScene usa ExecuteAlways, cria materiais durante OnEnable e atribui ao MeshRenderer, inclusive no Editor. AssetMode dispara a decodificação síncrona e as texturas geradas não têm DontSaveInBuild. Próximo teste: impedir serialização dos objetos temporários sem desativar as prévias, confirmar que a navegação em Classic usa a fonte nativa, que o Redesigned baixa apenas o interior visitado, e comparar a exportação com os mesmos parâmetros.
- Os 26 backdrops HD (1.707.160 bytes serializados) são carregados antes de o material Redesigned trocar para o fractal. Os Classic continuam sendo desenhados e o backdrop_02 HD é fonte de ferramenta para o portal. Os 39 atlas Community com RetailActions de mesmo ID são diferentes em tamanho e o SpawnActor ainda depende da presença de Community. Há seis IDs somente Community (02, 06, 15, 16, 17 e 1d).
- Nenhuma alteração em assets ou runtime. Inventário com hashes em Validation/WebBuildBudget/Scenery/embedded-atlas-audit.json. Graphify tentou abrir mas falhou no uv trampoline. Rastreamento pelo índice, GRAPH_REPORT e código. Console atual do Unity sem erros, sem falha de compilação. A exportação audita o player anterior à mudança de pré-carregamento e cache do navegador.
## Atlas Community duplicados de monstros (2026-12-03)

- `TowerGameController.SpawnActor` agora carrega `Monsters/RetailActions/monster_XX` primeiro e inicializa `MonsterTurnSpriteView` mesmo se o Community fallback nao existir; usa Community apenas para especies sem RetailActions. `MonsterTurnSpriteView` continua preferindo RetailActions no `Awake`.
- `Tools/build_community_monster_atlases.py` deixa de gerar o fallback estatico quando existe um atlas RetailActions correspondente. As animacoes remotas em `StreamingAssets/Monsters/Community` continuam sendo geradas. `Tools/build_monster_hd_variants.py` usa RetailActions como fonte dos indices de paleta e cai para Community nos seis casos sem par.
- 39 atlas Community duplicados e seus `.meta` foram arquivados fora de `Assets` em `Validation/MonsterCommunityAtlasDedup/Archived/Community`; varredura de GUIDs em assets serializados encontrou zero referencias. Os seis Community sem equivalente RetailActions continuam em `Resources`. O manifesto registra caminhos, hashes e GUIDs; foram removidos 381076 bytes de `Resources`.
- Verificacao estatica: 39 pares e metadados conferidos, hashes do arquivo de auditoria validados, zero referencias GUID, sintaxe Python validada. O build Unity/Console fica com o agente raiz; nao rodei Play.

## 2026-12-03 — Aliases para PNGs duplicados em Resources

Arquivados 25 pares PNG/.meta exatos: Reimagined/Tower/KohWeaponsHD/WandMotion06 (igual a WandMotion03) e 24 water_tiles em Classic/Reimagined (v23 igual v01; v06/v08/v09/v10/v11/v12/v14/v15/v17/v18/v19 iguais v03 em cada modo). `AssetMode.Load<Texture2D>` resolve estes nomes lógicos para o atlas canônico apenas quando o caminho original não existe; `TextAsset` e o modo selecionado continuam independentes. Fallback de textura com chave HD streamada também tenta o PNG Classic canônico quando o nome lógico não tem mais cópia Classic. Arquivos arquivados em `../Old Files/Exact duplicate resource textures 2026-12-03/Resources`, preservando seus `.meta`/GUIDs. Hashes dos 25 arquivos arquivados conferidos contra os canônicos; buscas por GUID não acharam refs serializadas.

Kim.png/KimBig.png/KimLittle.png foram mantidos: o conteúdo PNG é igual, porém Kim usa importer sem compressão e limite padrão 4096, enquanto Big/Little têm compressão e limite padrão 2048; além disso, as chaves Big/Little são consumidas pelo carregamento de sprites HD e JSON. JSONs não foram alterados. Não executado Unity/build/Play a pedido; Graphify não iniciou (`uv trampoline failed to canonicalize script path`).

## 2026-12-03 — Impedir que prévias de interiores sejam incorporadas no WebGL

- TownInteriorScene marca renderizadores gerados, malhas, materiais e o fundo submerso como DontSaveInEditor/DontSaveInBuild. StreamedTextures aplica as mesmas flags aos atlas decodificados pelo cache. As dependências serializadas de geometria e texturas nativas permanecem nas cenas para reconstrução em runtime.
- RetailFloorMesh solicita o fundo estático somente no Classic. Os 26 PNGs HD e .meta foram arquivados em `../Old Files/Redesigned unused tower backdrops 2026-12-03`, sem consumidores por GUID. O instalador conserva a geração do portal diretamente do recorte da fonte HD.
- A validação isolada no Editor, sem Play ou save, passou na casa nível 1, no restaurante e na piscina restaurada. Foram verificados 81 materiais HD temporários, a restauração Classic, 26 fundos Classic e o fallback do pacote ausente. Evidência em Validation/WebBuildBudget/EmbeddedAtlasFix/editor-result.txt.
- A exportação WebGL Brotli build_ab6b705ec7d2 concluiu com zero erros e 10 avisos. O .data.br passou de 440.309.331 para 149.158.953 bytes (-66,1%); a pasta completa passou de 947.054.739 para 653.451.612 bytes. O inventário do binário e o BuildReport concordam em 2.935 texturas. A auditoria encontrou zero atlas HD embutidos nos interiores e zero fundos HD estáticos. O BuildReport confirma 39 atlas RetailActions e seis Community.
- O Editor recompilado resolveu 12 aliases de água em cada modo, o alias WandMotion06 e os 45 atlas de monstros. O spawn isolado confirmou Dragon/RetailActions e Flame/Community nos dois modos. O Chrome com perfil isolado abriu o player e solicitou zero atlas de interiores na inicialização. Não houve percurso completo em partida. Relatórios em Validation/WebBuildBudget/EmbeddedAtlasFix.
- O arquivo AzureDreams-UnityPlay.zip tem 654.105.754 bytes, 2.814 entradas e index.html na raiz. O CRC de todas as entradas passou. A validação é local.

## 2026-12-03 — Cache compartilhado de atlas HD no WebGL

- StreamedTextures usa uma chave canônica para a fila, o blob pré-carregado, a decodificação e a entrada Texture2D quando formato, dimensões, mips e amostragem coincidem. A geração e o limite de memória contam uma entrada. Solicitações anteriores à tabela de aliases são reunidas sem perder a ordem da fila. Ready ainda notifica cada caminho lógico solicitado.
- 199 dos 225 aliases da exportação anterior são elegíveis. Os 26 aliases de residentes com nomes distintos conservam instâncias próprias porque a troca de estilo usa o nome do atlas para buscar o banco de animação.
- Validação Edit Mode com a tabela real e um retrato HD confirmou uma única instância para dois caminhos, 1.398.128 bytes contabilizados uma vez, dois callbacks, atualização de geração, proteção de amostragem e limpeza de espera em falha. Evidência em Validation/WebBuildBudget/SharedAtlasCache. Código compilado fora do Play. A exportação anterior serviu de fixture; impacto no tempo de quadro do navegador ainda não medido.

## 2026-12-03 — Deduplicação lossless de PNGs fora dos blobs HD no WebGL

- O pós-build chama dedupe_webgl_media.cjs depois de repack_webgl_hd_textures.cjs. SHA-256 agrupa apenas PNGs não vazios e uma comparação byte a byte confirma cada remoção. Os arquivos-fonte e os índices lógicos continuam intactos.
- Retratos de diálogo e ícones de chão resolvem o arquivo canônico pelo Media/image-aliases.txt apenas no WebGL. ResolveMedia ainda decide o modo antes do alias. A galeria continua usando o nome lógico do download. Para Community, o manifesto do build reescreve somente action.file, com os nomes, quadros e durações originais.
- Verificação em cópia isolada dos arquivos atuais: 62 aliases de mídia, 94 cópias Community, 327 ações verificadas e 1.529.076 bytes de economia líquida após a tabela. Uma segunda execução produziu o mesmo resultado. O Unity interpretou a tabela e decodificou os 55 PNGs canônicos de mídia. Compilação sem erros, dry-run WebGL válido, sem nova exportação completa. Evidências em Validation/WebBuildBudget/MediaDedup.

## 2026-12-03 — Exportação WebGL com as otimizações verificadas

- A exportação release Brotli build_0fe01ada2cdf concluiu com zero erros e cinco avisos. A pasta final ocupa 649.836.418 bytes contra 653.451.612 da exportação anterior. O .data.br ocupa 149.157.251 bytes e continua com zero atlas HD de interiores e zero fundos HD estáticos embutidos.
- A exportação efetiva contém 62 aliases de mídia e 95 de Community, com 1.230.138 bytes líquidos eliminados por essa etapa e todas as 327 ações verificadas com bytes e dados de animação iguais. O cache compartilhado foi confirmado nos metadados IL2CPP e 199 dos 225 aliases HD da nova tabela são elegíveis. A diferença total entre builds inclui o restante do estado atual do projeto.
- Chrome isolado abriu o player e não baixou atlas de interiores na inicialização. ZIP de entrega com 650.459.726 bytes, 2.658 arquivos, index.html na raiz e teste de CRC de todos os membros aprovado. Relatórios em Validation/WebBuildBudget/VerifiedOptimizations. Sem publicação nem medição de FPS em partida.

## 2026-12-03 — Atlas de equipamento duplicados

Comparação do export atual de Resources/Reimagined/Tower/KohWeaponsHD com `Validation/WebBuildBudget/VerifiedOptimizations/embedded-atlas-audit.json` encontrou duas duplicatas exatas: Sword11/Sword12 (pixelHash e objectHashWithoutName iguais no relatório; 1.310.840 bytes serializados cada) e WandStatic03/WandStatic06 (hashes iguais; 1.310.844 bytes cada). PNGs atuais e importers também são iguais em cada par; os GUIDs removidos não tinham refs serializadas. `AssetMode.Load<Texture2D>` mantém as chaves lógicas Sword12→Sword11 e WandStatic06→WandStatic03. Arquivos e `.meta` arquivados em Old Files. Bytes de textura serializados evitados no BuildReport: 2.621.684; PNG bruto arquivado para esses dois: 13.469 bytes. WandMotion06 já tinha alias anterior a WandMotion03 e não foi contado como economia nova. JSON/poses não mudaram. Validação offline de hashes, metadados, GUID e aliases; sem Unity/build.

## 2026-12-03 — Validação de transições WebGL e da deduplicação de equipamento

- Medição local por requestAnimationFrame em Chrome headless isolado, RTX 3060. Picos: torre 1F via F2 170 ms, saídas da biblioteca e restaurante 60 ms, primeira entrada no restaurante 55 ms, entrada na biblioteca 45 ms e reentrada no restaurante 15 ms. Baselines estáticas até 5,2 ms. Uma amostra por cenário; não atribui a causa do pico no motor nem cobre os elevadores.
- Unity Edit Mode: Sword12 → Sword11 e WandStatic06 → WandStatic03 retornaram a mesma textura em cada par; 10 poses equivalentes em retângulo, pivô e escala, guard do Classic confirmado. O pack_koh_weapons_hd.py preserva aliases arquivados em regeneração se os PNGs forem idênticos. Teste isolado verificou a deduplicação e a instalação independente quando a arte muda.
- Release Brotli build_bc3fbaad000b concluída com zero erros e sete avisos em outras partes do projeto. Audit do .data.br verificou ausência dos dois duplicados, igualdade dos pixels canônicos e 2.621.684 bytes de textura serializada removidos. .data.br 149.157.251 → 149.152.439 bytes. O pacote completo encolheu 1.328.696 bytes, principalmente por outras mudanças nos retratos e no Community.
- Build inicia no Chrome isolado e o ZIP de Unity Play tem 649.131.100 bytes com CRC conferido nos 2.658 membros. Evidências, pacote e instruções em Validation/WebBuildBudget/Transitions. Sem publicação.

## 2026-12-03 — Pré-carregamento do primeiro andar no despertar inicial

- O estado Wake do prólogo inicia a preparação. A fila de StreamedTextures admite uma solicitação especulativa por vez depois do tráfego normal. Uma solicitação real pode assumir a chave pendente ou a requisição em voo. No Redesigned são oito blobs de Pulunpa, Noise e Troll, o atlas do Kewne e os seis quadros de retrato do portão/tutorial. O elevador reutiliza seu carregador e sua textura existente. O Unity prepara mapas 03/06/07/08, geometry_2b, atlas de piso e água, fundo Classic, ícones nativos e layout HD do Kewne por Resources.LoadAsync com prioridade -1.
- GroundItemIcons usa os 46 caminhos do manifesto. O download segue o alias canônico, guarda PNG comprimido no controller e só decodifica ao exibir o ícone, espaçando uploads por frame. A troca de área libera os sprites e preserva os bytes para o primeiro andar. Classic usa os recursos nativos.
- Unity Edit Mode PASS para caminhos, fila baixa de um slot, precedência dos exteriores, promoção sob demanda e prioridade dos Resources. Build release build_3e52050202ac concluída com 0 erros e 5 avisos. Chrome RTX 3060 com perfil limpo: 61 downloads de fundo no despertar (8 monstros, 7 Kewne, 45 PNGs canônicos e 1 elevador), depois do tráfego do quarto. Na rota real casa–portão–1F nenhum desses arquivos foi solicitado de novo. Maior intervalo observado no despertar 20 ms e na entrada 120 ms. A amostra usa o skip dos diálogos e não mede economia de tempo em comparação pareada.
- Evidência em Validation/FirstFloorPreload e ZIP de Unity Play com 646.541.504 bytes, 2.657 membros e CRC validado. Graphify via MCP consultado. CLI local falhou no uv trampoline.

## 2026-12-03 — Auditoria de mídia externa

Música de área já está fora do player Data: `TowerGameController.Music.cs` resolve nomes para `StreamingAssets/Media/Music` e overlays `Media/Reimagined/Music`; a cena não serializa faixas completas. A única música em Resources é `Music/LevelUp.ogg` e `Reimagined/Music/LevelUp.mp3` (stinger curto de gameplay), carregada via AssetMode por chamada; não migrei essa AudioClip porque alteraria contrato de estilo e exigiria runtime de stream de áudio. `BabyCry` e demais efeitos continuam Recursos/Sfx, fora do escopo de trilhas.

Vídeos já são externos: `Title/KONAMI.mp4`, `Title/LOP1_WS.mp4` e `Media/Prologue/{JO001_WS,JO002_WS,JO003_WS,LOP2_WS}.mp4`, carregados por VideoPlayer.url nos scripts Title/Prologue; sequência do título segue os nomes em `_openingFiles` da ReimaginedDemo e guarda LOP1_WS para o fundo. Não mover nem renomear esses fluxos. Cena ReimaginedDemo serializa `_prologueAngel` como GUID `9874b9629b3d4ae5990b2085a5dc6074`, portanto a textura do anjo ainda carrega por referência de cena apesar do fallback para StreamingAssets em `StartPrologue`; o outro controller serializa null. Retratos de monstro permanecem em MonsterStatusPortraits.asset por GUID (286 itens, muitos portraits embutidos); são dados vinculados à UI/estados e ficaram intocados nesta tarefa.

Nenhuma alteração de mídia necessária/segura de forma independente. Auditoria baseada nos scripts, scene YAML e BuildReport anterior; Graphify indisponível por falha uv trampoline. Não rodei Unity/build.


## 2026-12-03 — Pacotes WebGL, recursos exatos e descarte do prólogo

- Menu Azure Dreams > WebGL > Build Deferred Resource Player: publica os arquivos dos pacotes na pasta local da build. O índice mantém os caminhos lógicos. Monstros, recursos da torre e vinhetas de nível saem do carregamento inicial; música e vídeo já distribuídos como StreamingAssets continuam acessíveis pelos caminhos existentes, inclusive a abertura Konami e LOP1_WS.
- Recursos idênticos em bytes e configurações de importação: 118 cópias removidas, 2.384.328 bytes de fontes somadas. As referências diretas dos interiores foram redirecionadas aos GUIDs canônicos. AssetMode preserva os caminhos e os tipos originais via DeduplicatedResources.txt. O banco de animação dos moradores depende da chave lógica, inclusive quando dois bancos compartilham uma textura Classic. Backups com .meta e lista em Validation/DeferredWebGL/Dedupe.
- O anjo é descarregado ao sair de suas páginas. Em Wake, os sprites e áudio exclusivos das cenas anteriores são desalocados, inclusive os bancos de Guy, Nico jovem e Koh jovem. Os quatro filmes liberam o player e a textura de vídeo quando cada filme acaba ou é pulado. FinishPrologue e OnDisable cobrem a saída antecipada e o descarte residual. O navegador pode manter os arquivos no cache HTTP para novas partidas.
- No Editor foram confirmadas a resolução dos 118 aliases, a recarga do atlas de Nico jovem depois da liberação e a sobrevivência da textura não relacionada TableProp. A build intermediária passou com 0 erros, confirmou a solicitação atrasada de boot_shared e tower e chegou ao primeiro andar no Chrome isolado.

- Com o staging por arquivo + .meta, a build foi concluída e os 762 caminhos foram conferidos no retorno. Nenhum asset das raízes de Torre/Monstros/Música ou MP4 consta como recurso incorporado no BuildReport. Resultado final em Validation/DeferredWebGLFinal: data.br 84.509.183 bytes (antes 149.136.766), ZIP 673.405.023 bytes com CRC validado, 0 erros e 2 avisos. Auditoria de texturas serializadas: 8.815.896 bytes redundantes sob o critério de hash sem nome, ante 23.440.308 na primeira build com pacotes externos.
- O teste WebGL observou play/ended/emptied em JO001, JO002 e JO003 e play/emptied após pular LOP2. O Editor confirmou que o atlas HD de Guy sai do cache, um atlas não relacionado permanece e uma mudança de estilo mantém a chave de animação própria de um morador deduplicado.
- A inspeção no navegador encontrou texturas da cidade quebradas após a limpeza em 01fadecd. Monsbaiya.obj declara mtllib catalog.mtl, necessário para os nomes usados na substituição de materiais em BuildTownMap. Restaurei catalog.mtl e seu .meta do commit anterior. O Editor reconheceu 123 materiais nomeados e o mesh no relatório final voltou ao mesmo tamanho serializado da build intermediária visualmente saudável.
- Validação final no Chrome isolado: saída da casa com fachadas e terreno visíveis, chegada ao 1F com piso/monstros e transferências de boot_shared e tower. Capturas em Validation/WebBuildBudget/Transitions/release-town.png e release-tower.png.


## 2026-12-03 — Avisos de compilação em TowerNaturalFoliage

TowerLeafColor em Assets/AzureDreams/Shaders/TowerNaturalFoliage.cginc agora atribui a cor em ambos os ramos e usa um retorno comum. A fórmula de solo e a de folha foram preservadas. ShaderData.Pass.CompileVariant reproduziu o aviso antes e compilou seis variantes sem mensagens depois, cobrindo os dois subshaders em GLES3/WebGL e DX12/Windows. O aviso temporário de data do include durante a primeira importação deixou de aparecer após o refresh síncrono. Validação feita no Editor fora de Play Mode, sem exportar outro player. As mensagens do IL2CPP descrevem a geração de C++ em arquivos separados.


## 2026-12-03 — Chamas no Flame HD

Adicionado FlameFireHD.shader e MonsterTurnSpriteView.FlameFire.cs apenas à apresentação Redesigned. O efeito acompanha as 60 poses com pontos no interior da viseira e no vão entre as botas. A máscara do atlas protege o metal e o escudo. Vistas traseiras e posições com a viseira encoberta mostram somente o fogo inferior. Os pontos foram medidos na arte HD a 288 px/unidade independentemente da compactação do atlas para 216 px/unidade. A estrutura de sprites filhos do original foi conferida em spawn_animated_monster no decomp de Flame. A colocação segue a referência do usuário. Validação no Unity fora de Play Mode: três variantes GLES3/DX12 sem mensagens, oito direções com fogo inferior e viseira confirmada na vista frontal, fases animadas diferentes e troca para Classic sem o novo efeito. Prévia em Validation/FlameHD/openings-preview.png.


## 2026-12-03 — Hélice do U-Boat HD e diagnóstico da build

O atlas efetivamente carregado já estava sem a hélice estática, confirmado por igualdade do DXT5 descomprimido com a fonte anterior à pintura. UBoat.json recebeu âncoras da hélice para 45 de 80 poses, calculadas com o mesmo ajuste de casco da arte anterior. ActorSpriteDepth e UBoatPropeller.hlsl desenham o cubo fixo e quatro pás a duas rotações por segundo. A projeção acompanha a pose; Classic, frente e diagonais dianteiras ficam sem o efeito HD. A velocidade é uma escolha visual. Unity compilou seis variantes de shader sem mensagens (DX12/GLES3). A prévia no Editor confirmou movimento em cinco direções visíveis, ocultação nas três demais e limpeza ao trocar para Classic. Sem partida em Play. Validation/UBoatTail/Rotation/preview.png.

Removidos bestDistance e distance sem uso em TryFindManagedCreatureCell, preservando o filtro Manhattan por célula. O Console registra Build and Run como Succeeded em 709 s, às 18:49:11, e a falha Token Exchange depois da build. É falha de autenticação do Editor. As linhas do IL2CPP registram a separação de métodos em arquivos C++ durante a geração de código.

### 2026-12-03 — Wreath: retrato HD da gravidez

O Redesigned ganhou Wreath_variant1_frame0 (1024 × 1536, RGBA), criado com ImageGen a partir da pose Classic e do retrato HD aprovado. O PNG mestre está em Validation/PortraitPngs/Reimagined/Portraits/Dialogue. O blob DXT5 com 11 níveis de mip usa o caminho existente da Wreath no prólogo e está registrado em media_overlay.txt e hd_streamed.txt. O retrato Classic continua no caminho original. Editor: índices importados, decodificação DXT5 e transparência verificadas em textura isolada. A cena do prólogo e o download WebGL não foram executados.

### 2026-12-03 — Wreath: DXT5 do PNG aprovado

A variante HD de gravidez agora vem de _Redesigned assets/Portraits/Accepted/Wreath_variant1_frame0.png (SHA-256 3c72ba4687d2e6e293a02a90f5deaebfc3786b94e95899eee133aa866ff7c4c3). O PNG mestre foi atualizado com os bytes aprovados e o blob em StreamingAssets/HdArt/Media/Reimagined/Portraits/Dialogue foi reconstruído em DXT5 com 11 níveis de mip, mantendo GUID e manifestos. Decodificação offline confirmou 1024 × 1536, orientação e transparência. O Unity estava em Play Mode, sem teste visual do novo blob em partida.

### 2026-12-03 — Wreath: variante 2 aprovada em DXT5

O PNG aprovado de Wreath_variant2_frame0 foi copiado integralmente para Validation/PortraitPngs. Seu DXT5 de 1024 × 1536 (11 mips, 482585 bytes) está em StreamingAssets/HdArt/Media/Reimagined/Portraits/Dialogue, registrado nos dois manifestos. Classic preservado. A variante 2 continua como alternativa do retrato WreathBrokenAmulet no prólogo. Decodificação e transparência validadas em textura isolada no Unity, sem testar a cena em partida.

### 2026-12-03 — Flame HD: chamas da referência e correção das pernas

O Redesigned usa chamas animadas no topo do elmo, brilho interno na viseira e um jato em cada bota visível. Os pontos acompanham as 60 poses e o espelhamento do sprite, com recorte pela armadura e pelo escudo. As botas extras dos quadros 52, 53, 55 e 56 foram retocadas no atlas e na máscara DXT5. Os quadros 36, 37 e 39 já tinham duas botas no desenho e receberam novos pontos de emissão para distinguir fogo e arma. O instalador incorpora as quatro correções de arte em ArtExperiments/FlameHD/FullSheet-v1/boot-corrections. Prévia GPU do atlas entregue em Validation/FlameHD/reference-fire-preview.png. Render isolado de 60 cels, variação temporal, espelhamento, shader GLES3/D3D12 e compilação isolada do trecho C# conferidos. Unity estava em Play Mode, sem recarregar a partida ou validar o controller integrado em jogo.

### 2026-12-03 — Weedy: piscada estável no retrato com o livro

No Redesigned, os quadros semi-fechado (1) e fechado (2) da variante do livro são cópias do quadro aberto (0) com retoque do ImageGen limitado aos olhos. PNGs mestres e Accepted sincronizados, blobs DXT5 atualizados nos caminhos existentes. A decodificação isolada no Unity confirmou igualdade exata fora dos blocos dos olhos e igualdade de todo o canal alfa nos três quadros. O Classic, o quadro 0 e a seleção das fases do diálogo foram preservados. Prévia em ArtExperiments/WeedyPortraitHair/StableBookBlink/eyes-preview.png. Diálogo completo não executado em partida.

### 2026-12-03 — Menu de título: corte na primeira linha

As opções do menu de título em TowerGameController.Title.cs agora pintam o rótulo e o contorno em uma área com folga vertical e sem recorte local. A área de clique e a posição dos cristais usam a linha original. Unity recompilado sem erros; Console sem erros/avisos ativos. A fonte OpenDyslexic e o estilo Crisp foram verificados para cinco rótulos em sete tamanhos de tela, incluindo o descendente de j e g em Novo jogo. Sem captura visual da tela de título após a mudança.

### 2026-12-03 — Travamento WebGL ao entrar na cena do nascimento

O WASM do Unity Play e a release local anterior ao ajuste chegaram a `DeflateStreamNative.CreateZStream` via `GZipStream` no carregador de texturas HD. A release local reproduziu o trap ao carregar a arte de interior da casa do Koh. `StreamedTextures.cs` agora usa o worker WebGL de HD para gzip, Brotli e deltas, tanto para downloads novos quanto para dados de prefetch. A descompressão gzip nativa continua no Editor e nas plataformas locais. Os formatos dos blobs, aliases e a seleção de arte de fallback foram preservados.

Evidências em `Validation/UnityPlayCrashDiagnostic` (`stack-mapping.txt`, `ReleaseBefore/events.json`, `worker-results.json`). O teste isolado do worker comparou bytes de gzip, Brotli e deltas e verificou a rejeição de entradas inválidas. O Unity Play publicado ainda precisa receber o novo build.
A release WebGL corrigida (ExplicitlyThrownExceptionsOnly) compilou com 0 erros e 4 avisos de tamanho de método IL2CPP. Em perfil limpo do Chrome, Novo jogo exibiu o vídeo do nascimento, a fala de Guy e a cena seguinte com a jovem Nico. Nenhuma exceção fatal nem falha HTTP. Capturas em Validation/UnityPlayCrashDiagnostic/ReleaseAfter e build em Validation/UnityPlayCrashDiagnostic/FixedRelease.

### 2026-12-03 — Guy HD no quarto do prólogo

O banco de campo gy entra no prefetch da abertura e é solicitado para decodificação durante o filme do nascimento. Ao entrar no quarto, inclusive com o filme pulado, a cena usa a espera de até três segundos já existente para dar tempo ao sprite HD no Redesigned. A seleção do Classic segue o banco original. Release WebGL compilou com 0 erros e 4 avisos IL2CPP. O Chrome confirmou Guy HD durante o choro e a primeira fala dele, sem exceções ou falhas HTTP. Capturas GuyHdBaseline e GuyHdBrowser e build GuyHdRelease em Validation/UnityPlayCrashDiagnostic. Publicação no Unity Play pendente.

### 2026-12-04 — Elenco do prólogo pré-carregado e indicador de vida legível no WebGL

ProloguePreload.cs coloca os sprites de Univern (atlas e máscara), Nico (jovem e adulta) e Jorda e os retratos HD usados no prólogo antes da fila de cenário. Reaproveita as requisições especulativas de baixa prioridade. O Chrome registrou os downloads ainda na abertura do Anjo.

RetailArt.cs e HudTextCache.cs usam um único rótulo ajustado à largura e à altura da placa de vida, com a ordem do texto de cada idioma. O WebGL anterior reproduziu a perda dos dígitos do máximo em inglês. A release atual mostra 016 / MAX 016 nas duas resoluções capturadas. O teste entrou no piso por uma chamada de teste no navegador, sem usar os saves do Editor. Nenhum erro HTTP ou exceção no Chrome. Build WebGL com 0 erros e 4 avisos IL2CPP. Evidências CastHudBaseline e CastHudBrowser e saída CastHudRelease em Validation/UnityPlayCrashDiagnostic.

### 2026-12-04 — Koh deitado sobre a cama

ActorSpriteDepth.cs usa um plano de profundidade horizontal a 0,52, logo acima das superfícies de colchão de 0,50 nas malhas dos três quartos. WakeUp.cs e Prologue.cs aplicam o plano enquanto Koh está deitado e o liberam ao levantar. A correção preserva o sprite e a posição. Build WebGL com 0 erros e 4 avisos IL2CPP. No Chrome, o retorno da torre mostrou o contorno completo da bota que antes era encoberta. Também foram conferidos o despertar do prólogo e Koh em pé após a saída da cama. O teste visual usou a casa nível 1. Evidência em Validation/UnityPlayCrashDiagnostic/BedBeforeScreencast e BedAfter. Build KohBedRelease.

## 2026-12-04 — Interiores ao acordar e apresentação da torre

O prefetch ao acordar percorre town_interior_prefetch.txt depois dos recursos do caminho e do primeiro andar. O gerador usa os inventários de superfícies e objetos. StreamedTextures.PrioritizeRoom promove os atlas do destino. No Editor, os 1.534 caminhos de 42 interiores foram resolvidos, 62 pedidos do restaurante passaram à frente de 43 da biblioteca e a fila de fundo retomou. Validation/FirstFloorPreload/Validate.cs passou.

TowerGameController.RetailFloorMesh preserva as faces laterais adjacentes ao vazio. Em 12 layouts do primeiro andar, as 19.065 faces expostas foram preservadas. O portal Redesigned usa PortalSoft com transparência nas quatro bordas. A pira Redesigned usa duas lâminas de fogo animadas e menos faíscas. Prévia isolada em Validation/BrazierFlameHD/flame-preview.png. Portal verificado por material e shader. A sequência completa e a rede do navegador não foram exercitadas.

## 2026-12-04 — Koh virado para cima na AuraBike
KohSpriteView fixa a vista traseira na célula 12 e aplica vibração vertical a 5 Hz, amplitude 0,15 pixel nativo. Conferidos a sequência, dimensões dos atlas e amplitude. Editor em Play, sem teste visual da partida.

## 2026-12-04 — Laterais das mesas do restaurante
TownInteriorScene guarda UVs Classic e HD das mesas de refeição. No Redesigned as 92 faces de bordas e pés usam madeira limpa do próprio atlas. Seleção integral dos triângulos verificada em geometry.json; recortes do DXT5 conferidos em Validation/RestaurantTableTop/table-side-comparison.png. Sem captura em partida (Editor em Play).

## 2026-12-04 — Laterais expostas nas duas torres
Validation/FirstFloorUnderside/AllFloors.cs exercita 280 gerações em 140 andares, incluindo 47 mapas ampliados. A rotina compartilhada preservou 117919 faces na torre principal e 403735 na segunda. A verificação adicional encontrou entrada de textura para cada face examinada. Controle sintético de vizinhança vazia e sólida aprovado. Teste de dados no Editor, sem percurso visual.

2026-12-04 — Cadeiras do restaurante: TownInteriorScene.HdObjects aplica madeira limpa nos dois materiais exclusivos dos encostos no Redesigned. UVs conferidas na geometria e materiais 33/35 confirmados em preview isolada no Editor. Sem captura visual em partida.
2026-12-04 — Assentos das seis cadeiras do restaurante no Redesigned usam o recorte do encosto via TownInteriorScene.HdObjects.cs. UVs medidas na geometria, sem inspeção visual em partida.
2026-12-04 — Pernas e base das seis cadeiras do restaurante ligadas à mesma madeira do encosto no Redesigned (page_6_clut_29508). Limites UV e posições conferidos no geometry.json. Aparência em partida ainda sem verificação.
2026-12-04 — Coppe aproximado 0,65 tile do balcão da cozinha (+Z em SpawnInteriorResidents), deixando a posição base em Z12,65 atrás da borda Z13 medida na geometria. Sem inspeção visual em partida.
2026-12-04 — Tutorial Kewne: instruções de inventário, ataque, corrida e levantar agora interpolam GetBindingDisplayString da ação atual. Validação em objeto inativo no Editor percorreu 6 tópicos/10 páginas, confirmou flags63/sem repetição e remapeamento imediato. Falas continuam sendo as adaptações já existentes do projeto, sem restauração integral do roteiro PS1.
2026-12-04 — Dicas das duas crianças da fonte já usam GetBindingDisplayString para ataque/inventário/correr/pular; código e labels remapeados conferidos no Editor. Jorda no prólogo não cita botões; tradução de first level corrigida de primeiro andar para nível 1 em JordaPrologue.cs.
2026-12-04 — Nico jovem retrato7: braço próximo corrigido com ImageGen para anatomia normal e luva junto ao quadril. Três quadros (aberto/meio/fechado) instalados Accepted, Validation/PortraitPngs e blobs DXT5 existentes. Arte, prompt e backups em ArtExperiments/YoungNicoPortrait/ArmFix-v1. Runtime keys/dimensões1024 mantidas; sem conferir em partida.
2026-12-04 — Novo jogo inicia preload antes de Shared e da cena do Anjo. ProloguePreload aguarda texturas WreathResting/Newborn, sprite embutido BirthBlanket e atlas/retratos de Guy/Wreath/Nico jovem/Koh jovem antes de solicitar Jorda/Weedy. Depois retoma preload restante. Validação Editor de caminhos e barreira sequencial PASS; tempo de rede WebGL sem medição. Title.cs e ProloguePreload.cs.
2026-12-04 — Nico jovem frames1/2 recompostos sobre frame0 com somente regiões dos olhos das edições ImageGen anteriores; comparação RGBA confirmou zero pixels diferentes fora dos olhos. Accepted/runtime/blobs atualizados; backups e validation.json em ArtExperiments/YoungNicoPortrait/EyesOnly-v2.
2026-12-04 — Cidade começa preload após LoadPrologueCastGroup de Jorda/Weedy. StartTownPreloadAfterPrologueCast reutiliza fila e cursor de PrefetchTownAfterWake durante prólogo, mantendo prioridade anterior de Kewne/Nico/torre1; fila acrescenta178exteriores eAuraBike aos1534assets de residentes/interiores. Ao acordar, a mesma fila continua. Caminhos e ordem verificados offline; Editor compilou, medição de rede/Play não executada.


## 2026-12-04 - Prologue Portuguese accent encoding

Repaired mixed UTF-8/CP1252 source encoding introduced in recent edits to TowerGameController.JordaPrologue.cs (one CP1252 byte in nivel) and TowerGameController.Tutorial.cs (one byte in Inventario). Preserved all existing text and CRLF endings; both sources now have UTF-8 BOM. All 73 compiled Portuguese BlessingPages checked through read-only reflection, including acorda-lo/manhas with their correct accents; output Validation/PrologueAccents/compiled-lines.txt. Unity compilation succeeded and Console ground truth reported zero errors/warnings. Did not control the active Play session. Future source edits must specify UTF-8 explicitly because system Python defaults to CP1252. Backups Validation/PrologueAccents/Before.


## 2026-12-04 - Jorda optional control lesson

Owner-requested remake addition before the three retail tower secrets. Eight pages in JordaPrologue.cs implement No/Yes, trained acknowledgement, four control explanations, unlimited Repeat and optional remapping. JordaControls.cs supplies both language texts from the ten current InputAction binding labels, including Map after Inventory. Settings O and mouse-wheel zoom remain fixed as listed in Input Mapping. Prologue input and UI give Settings priority while open; the conversation is paused. Cancel/Back, O or X close the optional manager and resume at Secrets, requiring cancel release before hold-to-skip. Ordinary mapping Back still returns to Settings. Settings confirmation also accepts the current interact action. Existing secret-repeat branches bypass the new lesson. UTF-8 source encoding checked.

Validation/JordaControls/Validate.cs ran in stopped Editor on an inactive isolated controller without Awake/Start or PlayerPrefs writes. PASS for branch paths, lesson sequence/repeat, all three choice orders in English/Portuguese, all ten binding labels in both languages before/after overrides, both manager close methods, underlying advance blocked, and existing secrets-repeat path. Result in result.txt. Compilation and Console clean. No gameplay controlled, no WebGL build or visual playthrough made. Backups Validation/JordaControls/Before. Graphify query attempted, unavailable due uv trampoline failure. Code index regenerated.


## 2026-12-04 - Guy beside the birth bed

EnterPrologueHome now positions Guy at bed + (-1.05, 0, -0.85), nearer the upper outer corner instead of 1.85 tiles to screen-right. PresentPrologueActor presents stationary world +Z, down-screen with the bedroom camera yaw 180, toward Wreath. Same staging applies to Classic/Redesigned; art selection unchanged. Backup Validation/GuyBedCorner/Before. No gameplay driven or build generated; visual playthrough not performed.

2026-12-04 - Jorda controls lesson now explains passing turns after facing without moving. ControlsLift adds the requested rest/approach/Ho ho ho sentence, with label from _skipAction instead of fixed T, plus English translation. Existing isolated validation extended to eleven binding labels. Guy bed placement compiled without errors; visual playthrough remains unperformed.


## 2026-12-05 - Remove Space action and contextual jumps

Owner requested Q for town jump, F for race jump, and removal of Space. Removed the standalone _wait InputAction and its mapping row/lifecycle calls. Town movement and AuraBike jump use the existing Cancel action (default Q), fountain dialogue/hints follow it. Arcade jump uses Lift (default X) because Cancel asks to quit; race jump uses Attack (default F), separate from race back (Cancel/Q). Residents, race/arcade HUD and mapping labels use the matching actions. Tower wait via Space removed, Skip turn/T retained. Existing saved Wait overrides are no longer read; no PlayerPrefs were changed by the edits.

CrispButton and HudFormToggle route through PointerButton, which masks Space key events only while calling GUI.Button and then restores the event type, preserving control IDs and text-field spaces. This removes IMGUI implicit focused-button submission with Space without consuming remapped InputAction input. Unity reference source confirms native GUI.DoControl accepts Space/Return when keyboardControl matches (https://github.com/Unity-Technologies/UnityCsReference/blob/master/Modules/IMGUI/GUI.cs). Backups Validation/SpaceInput/Before and BeforeQ; static route checks PASS in routes.json. Unity compilation succeeded. Isolated GUI validation pending at this point.

Validation completed: Validation/SpaceInput/Validate.cs ran in stopped Editor in a temporary utility window, restored prior focus and closed itself. Eight assertions PASS: raw GUI.Button Space submission reproduced, PointerButton/CrispButton reject Space, both preserve Enter/mouse, TextField accepts spaces. Result Validation/SpaceInput/result.txt. Jorda controls regression PASS after action removal. Console ground truth zero errors/warnings; no gameplay controlled.


## 2026-12-05 - Dual bindings and separate gamepad mapping

Implemented two slots per action/direction for keyboard/mouse and gamepad independently. PlayerInputMapping owns versioned persistence, legacy keyboard preference loading, conflicts, clear markers and device-scoped default restoration. InputBindings partial adds gamepad defaults, dynamic device hints, cached menu navigation/repeat and release-before-capture with a 10-second timeout. Settings exposes both slots and device tabs/footer commands; essential confirm/cancel/settings retain one binding. Numpad digits remain reserved for debug. Existing Q town jump/F race jump/X arcade jump and no default Space action preserved. Camera zoom/settings now use mapped actions; keyboard-only guards removed from title/prologue, inventory, shops, checkpoints and related menus. Jorda/Kewne/fountain/minigame hints select the active device bindings. Documentation/InputMapping.md records defaults and limitations.

Unity compilation PASS. Validation/DualInput/{CatalogValidation,ControllerValidation}.cs PASS with virtual devices and inactive controller; persistence tests use only in-memory dictionaries. JordaControls regression and all eight SpaceInput IMGUI checks PASS. Console ground truth zero errors/warnings. No gameplay driven or owner saves written; no physical controller or WebGL hardware/browser test. Name entry still uses a keyboard for text; pad confirms the existing name. CODE_INDEX regenerated. Graphify MCP consulted; local graph update attempted but blocked by uv trampoline canonicalization failure (pre-existing environment problem). Backups Validation/DualInput/{Before,BeforeMenus}.


## 2026-12-05 - Proximity preload and main-thread pacing

Reports of movement stalls: replaced static all-interior/exterior speculative walk with nearest-door room plans (18 tiles, .5s checks; known resident banks before ordered surfaces/furniture; active interior stays focused). Exterior HD admission uses transformed submesh bounds within28tiles rather than the single city renderer bounds. Fixed initial mesh-level locality pitfall: real model validation localizes123submeshes and excludes27 at town center. Existing Kewne/Nico/Jorda/1F priority retained; grounditem prefetch yields to nearby rooms and embedded preload starts only while movement input is idle.

StreamedTextures limits simultaneous downloads3->2 and compressed speculative cache256->32MiB (strict oversized rejection/FIFO), processes one completed payload/frame separately from texture upload, applies backpressure to decode backlog, and queues cached async Get instead of synchronously decoding. Upload cadence while moving=.2s with bounded .5s slow-frame grace. WebGL old-generation decoded retention target700->320MiB; recently used textures remain protected, so this is not a total memory cap. No UnloadUnusedAssets, source-quality or PlayerSettings changes. Residents/TownObject/AuraBike/arcade consumers now filter Ready paths; global ArtChanged remains for explicit mode changes only.

Documentation/ProximityPreload.md cites Unity6000.6 web memory docs and lists limitations. Validation/ProximityPreload/{Validate,Rooms,Exteriors,Signals}.cs PASS in stopped Editor; async simulation preference restored without saving. Compile PASS. No owner gameplay controlled, no new full build/browser or tester-hardware FPS/p95 measurement. Resident preload map covers catalog-known actors; conditional actors absent there remain demand-loaded. CODE_INDEX regenerated; local Graphify update failed in uv trampoline, MCP/read-only dependency audit used. Backups Validation/ProximityPreload/Before.


## 2026-12-05 - General store vase ground contact

Large decorative vases reached the canvas bottom but used the native chain origin at y28/32 (pivot y=.125). As tilted world billboards, four native pixels / sixteen HD pixels lay below the terrain, clipping the foot. DecorPotSprite now anchors standing large_* sprites at canvas bottom (y0), preserving the authored tuple metadata, horizontal pivot, PPU, placement, collider/lift/throw behavior, and small/shard pivots. NativeSizedSpriteBinding retains the corrected normalized pivot through mode switches.

Validation/VaseGrounding/Validate.cs PASS24cases (4vases x2styles x3camera pitches) with inactive gameplay and isolated GPU previews. Before.png reproduced the clipped feet; after.png visibly retains all four bases. Unity compilation PASS; Console0errors/warnings. No owner gameplay or saves controlled. Backup Validation/VaseGrounding/Before.


## 2026-12-05 - Koh boot contact weight

Koh already has per-frame sole grounding and idle breathing that preserves foot height. To strengthen perceived floor contact without moving the body/root or changing gait, KohSpriteView now explicitly registers its body with ActorGroundShadow. Only its ordinary Redesigned boot poses use a tighter .48*width by .7 ellipse at .68 alpha, centered beneath the visible foot anchor through the configured camera ray. Generic contact remains .6*width/.38 and light-offset for other actors. The compact contact fades over the first .333world units above terrain; existing cast silhouette remains. Bike, swim, bath, dining, sleep, egg warming, bag and return poses bypass the boot profile; seated ActorSpriteDepth does too. Classic path unchanged. Blob transform cache now includes rotation so camera turns update the camera-oriented contact. No per-frame allocations/components/searches added by this change.

Validation/KohGroundContact/Validate.cs PASS24assertions: 8directions walking/running, grounded alpha/screen alignment, special-pose exclusions, airborne contact fade and Classic .5alpha. Isolated GPU before/after inspected; stronger contact is visible under both boots. Compiled with Console0errors/warnings; no owner gameplay or saves, no WebGL build. Backups Validation/KohGroundContact/Before. CODE_INDEX regenerated; Graphify consulted via subagent/MCP, local update still fails in uv trampoline.

2026-12-05 - Default Esc moved from Cancel/town jump secondary to Settings secondary. O remains Settings primary; Q remains Cancel/town jump. Explicit saved user overrides retained. InputMapping defaults table updated; isolated DualInput controller checks cover Esc without jump, O and Q. Unity compilation PASS.

2026-12-05 - Owner requested Space as default secondary Cancel/town jump alongside Q. InitializeDualInput now supplies that binding; Settings remains O/Esc. Explicit remaps retained. IMGUI PointerButton still suppresses implicit Space confirmation to avoid simultaneous confirm/cancel. Defaults documentation and isolated controller fixture updated. Compilation PASS.


## 2026-12-05 — Sair no título Windows

TowerGameController.TitleExit.cs disponibiliza Exit/Sair exclusivamente em RuntimePlatform.WindowsPlayer e chama Application.Quit. Title.cs acrescenta a quarta opção abaixo de Menu; contagem compartilhada ajusta layout e navegação existentes por mouse, teclado e controle. Editor, WebGL e demais plataformas mantêm três opções. Validation/TitleExit/Validate.cs confere todas as plataformas e o gate seguro no Editor; ControllerValidation passou as 19 verificações de entrada/navegação. Compilação e Console sem erros/avisos. Não foi gerada build Windows nem executado encerramento de um player. Graphify CLI continua indisponível (uv trampoline); índice regenerado.


## 2026-12-05 — Koh carregando: cintura corrigida

ImageGen corrigiu a anatomia da cintura/quadril nas 15 células das colunas12..14 da folha lift HD (cinco vistas, segunda passada). Instalação cirúrgica transfere apenas faixas da cintura/parte superior da calça; 29.714 pixels alterados, demais80células e pixels externos às faixas preservados exatamente em RGBA. Resources/Reimagined/Tower/KohActionsHD/lift.png mantém meta/GUID,3648x960,192px/célula,pivôs e144PPU. Classic, timings e código runtime intocados. Fontes, prompt, backup, comparativo e scripts em ArtExperiments/KohCarryWaistFix; resultado final lift-final.png.

Validation/KohCarryWaist/Validate.cs e Loader.cs passaram no Editor parado: limites das alterações,15células corrigidas,95índices de sprite e fallback Classic. Compile up_to_date, Console0erros/0avisos. Prévia antes/depois inspecionada; sem partida ou nova build. A regressão ampla anterior Validation/KohActionsHD/Validate.cs encontrou problema preexistente independente: hit.png tem3648x960 (contrato espera1728x960). Não foi alterado nesta correção; auditar separadamente. Graphify CLI falhou uv trampoline e MCP estava ocupado.


## 2026-12-05 — Koh carry: revisão quadril/pernas completos

Usuário rejeitou a correção de faixa por manter cintura invertida. V1 conservava as pernas espelhadas abaixo do recorte: corrigir apenas cintura não remove essa orientação conflitante. V2 substitui toda parte inferior gerada das15células12..14 (cintura até sola), sem espelhar seções do corpo. Atlas lift HD instalado, meta/Classic/código/timing preservados. Fontes, montagem e preview8direções em ArtExperiments/KohCarryWaistFix/LowerBody-v2; anterior guardada. ValidateV2 PASS36.756pixels somente nas15regiões inferiores; Loader PASS95células/pivô/PPU/fallbackClassic. Ciclo8fases em cycle.png revisado; preview.html oferece reprodução animada. Nenhuma partida/build conduzida. Testes numéricos verificam recortes e carregamento, não perfeição anatômica.


## 2026-12-05 — Gato: patas atravessando terreno

TownCatAndBirds.CreateFrames usava pivotY.08 no gato enquanto root já estava em Ground(TownTerrainHeight). Borda inferior do billboard ficava abaixo do terreno e o plano opaco cortava as patas. Pivô do gato agora(.5,0) nas5poses, ambos estilos; pássaros continuam(.5,.08). Sem alteração de arte, alturas do terreno, estado/cadência ou arco de salto. Validation/CatGrounding/Render.cs reproduz corte à esquerda e patas inteiras à direita em before-after.png, inspecionado. Validate.cs PASS60combinações pose/estilo/pitch/flip; regressão TownCatBirdHD PASS13+8recortes,3trocas,12seleções,mesma dimensão mundo. Compilação concluída sem erros,Console0erros0avisos; Editor parado, sem partida/saves/build. GraphifyCLI falhou uv trampoline, mudança local de pivô sem novas dependências.


## 2026-12-05 — Koh carry reconstruído com silhueta Classic

Tools/koh_carry_hd_base.py chama koh_hd_base.guides(8)/koh_hd_parts.build(8),atlas lift19x5. Referência/smooth/mask/outline/regions/paleta/partes/legenda e guias porpose em ArtExperiments/KohCarryHDBase/Guided-v1. ImageGen20tiras+refinamentos,60desenhos completos para90células;pack_koh_carry_guided.py instala3648x960 sóRedesigned,sem montagem por cintura/pernas refletidas. ClassicSHA/meta/pivôs/144PPU/cadência preservados;anterior em before-runtime.png.

Manifest identifica12..14 como derivadasClassic,nãoROM. Anatomia corrigida diverge deliberadamente das silhuetas erradas. r02_c12 alias inteiro r02_c08 mantém pés voltados à esquerda. Relatório60/60presentes,13IoUs<.80(mín.606,seisderivadoscorrigidos;demais.778..7996),não afirmar conformidade perfeita. Contato inspecionado;GIF8direções em sheets/carry-eight-directions.gif.

Unity Loader PASS95células;GuidedRuntime PASS104seleções(HD64,Classic40nativas). Detectado preexistenteClassic_liftFrames12..14null:Awake pulaessascolunas,masHeldWalkColumnsasusa;24amostrasClassicexcluídasexplicitamente,pendênciaHANDOFF. Compile up_to_date/Console0erros0avisos,semPlay/saves/build. GraphifyCLI falhouuvtrampoline. Índiceregenerado;Pythonlocalem.agent-python/ignorado.

## 2026-12-05 — Koh carregando: retirar quadril invertido restante
Tools/pack_koh_carry_guided.py substitui poses inteiras 12/13/14 por 8/9/10 nas cinco vistas, sem espelhar partes. Segunda passada repete a primeira (nao cria passada oposta nova). HD lift.png reinstalado; Classic, GUID, demais poses e timing preservados. Backup/nota: ArtExperiments/KohCarryHDBase/DirectionFix-v2. Loader95 e GuidedRuntime104 PASS; Console sem erros/warnings no Editor parado. Sem teste de partida/build. O PASS testa selecao/contrato; anatomia revisada no contact, nao inferida pelo teste. Graphify falhou uv trampoline.

## 2026-12-05 — Koh carregando: segunda passada oposta de verdade
Substitui workaround DirectionFix-v2:20 key poses novas via ImageGen,4 por vista; contatos A/B com perna oposta e sobreposicao corrigida nas vistas lateral/diagonal.40cels HD7..14 instaladas; passing repetido somente dentro de sua passada, nunca alias A->B. Registro corpo inteiro:sola fixa, topo<=1px e cabeloX<.75px;55demaiscels eClassic pixel/hash preservados. Novo Tools/install_koh_carry_opposite_stride.py; packer antigo reaplica v3. Preview/prompts/backups/evidencia em ArtExperiments/KohCarryHDBase/OppositeStride-v3/README.md. Loader95/GuidedRuntime104 PASS no Editor parado,Console0erros0warnings;sem partida/build. Indice regenerado,Graphify indisponivel uv trampoline.

## 2026-12-05 — Koh carregando HD: apoio no chao e cadencia natural
Causa reproduzida no KohSpriteView real: HD herdava clearances nativos variaveis e faltava clearance12..14; sola lateralc13 ficava4pixelsnativos abaixo do pivot. HDlift6..14 agora usa pivot por linha medido no alpha (supportBottom55/55/57/56/56, padding.25), sem liftworldup herdado; ancora funciona com billboard inclinado. HdCarryclock8slotsuniformes a6fpsandar/7.5fpscorrer, antes10/15; velocidade do deslocamento intacta. Handbob nativo desativado apenasHDcarry. Classic e outros50pivosHD preservados; pixels do atlas identicos SHA0f441a92. Arquivos KohSpriteView.cs/ActionsHD.cs, novo Reimagined/Tower/KohActionsHD/lift-grounding.json, installer emite metadata eGIF167ms. Compile0erros; Loader95/Guided104/Grounding64direcoesfases x4pitches x2flips e AdvanceClock4casos PASS. Render10capturas5vistas em pisoopacoY0 e56.25graus inspecionado: antes botas cortadas/esquerda, depois completas/direita. Validation/KohCarryGrounding/{Validate,Render}.cs e side13-pivot-comparison.png. Console0erros0warnings,Editorparado,sem partida/build/saves. Graphify consulta falhou uv trampoline; indice regenerado.

## 2026-12-05 — Auditoria niveis monstros segunda torre
generate.c setup_dungeon_floor_encounters modo2 e spawn_floor_monster_from_table comparados com SecondTower/Experience/Floor/MonsterDen. Subida continua:4grupos,2herdadospreservamnivel,2novos andar+(rng&1);1F1–2,2F1–3,10F9–11,98F97–99,99F98–99,100F99. Cap99 doport intencional evitaBUGB016S original quepede100 no99e trava;nenhum runtime/balanceamento alterado. Validate.cs noEditorparado PASS32seedsx100floors,12800grupos+25600Actors,957selecoesduplicadas;compileup_to_date,Consolelimpo. Documentation/SecondTowerMonsterLevels.md; Validation/SecondTowerLevels expected-level-ranges.csv100linhas,validation-result.txt,source-hashes.json. Save/restoreoriginalnaoauditado;semROMemulador/Play/saves. Graphifyfalhouuvtrampoline.

## 2026-12-05 — Cajado e escudo afastados no ataque HD
ReproEditorreal:bodyHDpivot96,33/144PPU usado como nativo32,11/48PPU deslocava ambos64/22pixelsnativos. PositionHand agora normaliza bodyFrame.pivot por48/bodyFrame.PPU; unicaexpressao de runtime alterada, semarte/atlas/metas. Classic eancoraHDlocomotion preservados. Compile0erros, Validate432anchors(3armasx3escudosx8direcoesx3fasesx2maos) parityClassic.0001PASS, 12capturasGPUantes/esquerda depois/direita inspecionadas. RegressaoKohWeaponsHD105static900wand55shield105fallbackPASS;Console0erros0warnings. Validation/KohAttackEquipment Before/baseline/Validate/Render/README e attack-equipment-anchor-comparison.png. SemPlay/saves/build. Graphifyfalhouuvtrampoline;indice atualizado.

- [complete] 2026-12-05 — Koh tirando itens da bag: apoio das botas corrigido
  HD16quadros8x2 tinham sola4.5/1.5pxHD abaixo do pivot; bag-grounding.json agora mede suporte62/61nativo e padding.25, sem alterar pixels ou timing. Classic tinha o mesmo problema: CreateBagPoseFrames usa pivots nativos0pull/1close, mantendo os recortes originais. ActionsHD compartilha DTO de grounding e limpa cache ao trocar estilo; builders/installers regeneram metadata. CompilePASS; Validate32selections/16frames2flips +alphaClassic e4pitchesPASS;12capturasGPUantes/depois(4HD+2Classic) inspecionadas. RegressaoCarry64 eEquipment432PASS;Console0erros0warnings. Validation/KohBagGrounding; semPlay/saves/build. Graphify indisponivel uvtrampoline;indice regenerado.

- [complete] 2026-12-05 — Familiar salta ao sair da bag
  Summoning.cs agora mantem luz ancorada junto a Koh e revela familiar em meia escala elevado, saltando ate a celula reservada; fecha bag depois de aterrissar. Novo SummoningJump.cs aplica arco e escala, ambos estilos; finally restaura posicao/escala/renderers/input em cancelamento. Fonte original update_familiar_summoning.c case3 (posicaoKoh,altura0x10,escala0x800) e case4 (16ticks); curvatura.65 e interpolacao/tempo de voo16/30 sao adaptacoes de apresentacao, nao port exato do callback nativo. CompilePASS; Validate1320amostras8direcoes5alturas33tempos; Sequence4coroutines reais Classic/HD completar/cancelarPASS;5capturasGPU do trajetoClassic inspecionadas. Console0erros0warnings;semPlay/build/saves. Validation/FamiliarBagJump/Before,Validate,Sequence,Render,jump-stages.png. Indice regenerado;Graphify query falhouuvtrampoline. Revisao automatica da segunda compilacao havia falhado temporariamente por limite de uso; retomada compilou normalmente.

- [complete] 2026-12-05 — Animacao e som ao guardar familiar na bag
  Deselect e troca explicita recolhem familiar vermelho/azul com abertura/fechoKoh, luz reversa e encolhimento rumo a bag; novo FamiliarStoring.cs. Remocao logica continua sincrona; viewretida atefim; mortes/frutas/Beldo/transferencias implicitas mantemremocaoanterior. Som existente Sfx/Retail/704.ogg acionado depoisdaabertura, seletorconfirmado em store_recalled_familiar.c; update_familiar_deployment_change.c espera16ticks. Trajeto/interpolacao de escala e luzreversa sao adaptacoes, callbackvisualoriginalnaoportadoframeaframe. Summoning.cs aguarda recolhimento emtrocas, contador preservablockinput e cleanupfinally; ClearGenerated resetaestado. CompilePASS;Validate1320amostras+4coroutinesClassicHDcompletar/cancelar+audio4checks2stylesPASS;QueuePASSesperaoculto/lock/cleanup;regressaoSummon4PASS;5capturasGPUClassicinspecionadas;Console0erros0warnings. Validation/FamiliarBagStore backup,Validate,Queue,Render,store-stages.png. SemPlay/build/saves/escutaauditiva;indiceatualizado,Graphifyuvtrampolineindisponivel.

- [complete] 2026-12-05 — Ovo HD na funcao aquecer
  BeginEggWarming criava MonsterEgg temporario sem BindGroundItemIcon, omitindo overlayHD ja usado pelos ovos no chao. Agora registra mesmo ItemIconName/GroundIconSlot no cache/loadercompartilhado, preservando Classic, calor, nascimento e warming do ovo no chao. Eggs.cs6linhas,backup Validation/WarmingEggHD/Before. CompilePASS;fixtureBeginEggWarming real3checksPASS:Classicoriginal,HDcachedStreamingAssets/Media/Reimagined/GroundItems/egg.png,groundsemnovaview. SemPlay/rede/build/saves;Consolebaseline4BeldoNullReferenceException Beldo.cs192 oriundosPlaydousuario,semnovosexceptionsdestafixture. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Queda ao terminar de aquecer ovo sem clipping
  Native eHDwarming tinham14cels(depe/aterrissagem) comsuportealpha2px abaixo dopivo11. LoadWarmingFrames medealpha>=32 uma vez e ajusta apenaspivosabaixodoapoio para8.75;28posesaltas/sentadas pivo11 preservado,6paddingvazios. HdPoseFramewarming recebeFramesnativos e copia pivo normalizado; semliftworldup. CPUtexture descartadaaposmedicao; imagens e timings intocados. KohSpriteView.cs/ActionsHD.cs. CompilePASS;Validate84selecoestemporizadasClassicHD,42nonempty+6blankporbank/4pitches2flipsPASS;12capturasGPUantes/depois sobrepisoopacoinspecionadas;regressoesBag32Carry64PASS;Console0erros0warnings. Validation/KohWarmingGrounding backup,histogramasalpha descritosREADME,hashesarte,Validate/Render efall-pivot-comparison.png. SemPlay/saves/build. Indiceatualizado,Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Portao do primeiro andar ocupa tres tiles
  CreateInnerTowerDoor em Entrance.cs usa span3 no andar1 (anteslargura1ementradaforaTutorial); folhas/jambas ficamcentralizadas; altura eabertura/collisionlogic preservadas. Soleira usa widthlogico emvezdespanvisual paraficarcentralizadaquando corredor1. Tutorialja3inalterado; outrosandarespreservados; ambosestilos. CompilePASS/Console0erros0warnings;checagemestaticafolhas[-1.5,0]/[0,1.5] e soleiracentralwidth0/1/3PASS. Validation/FirstFloorGateSpan backup e layout-check.json. Nao capturadoportaoemcena/semPlay/build/saves. Graphifyqueryuvtrampolinefalhou.

- [complete] 2026-12-05 — Tampo da mesa do Ghosh em pedra
  Interior_21_rhodes_house superficie34 x14..21/z13..15/y.75 usava ilha32px atlaspage_22_clut_29386 comlampadas nasbordas. Novo TownInteriorScene.GhoshTable.cs remapeia somente56verticesUV do tampo para faixa depedralimpa V114.5..126.5native;3linhashooksOnEnable/RefreshHdObjects. HDonly;ClassicrestauraUVoriginais,trocaestilosuportada,semnovastexturas/blobs/downloads,restodasala/colisores/geometriapreservados. CompilePASS;ValidatePreviewScenePASS56UVs/apenasmascara/ClassicHD/verticestrianglescollidersintactos. RenderGPUactualstreamedatlas table-before-after.png inspecionado lampadasremovidas;Console0erros0warnings. Validation/GhoshStoneTable backup,Validate,Render,tile-proposal e table-before-after. tile-proposal imagemintermediaria(naoresultadofinal). SemPlay/saves/build. Indiceatualizado,Graphifyqueryfalhouuvtrampoline.


## 2026-12-05 — Collapse sprite floor support (Codex)
User reported Koh's collapsed pose clipping the floor. `KohSpriteView.LoadSleepFrames` formerly used fixed pivot11 and `_soleClearances` world-Y lift. The native grounding metadata matches all40 HD/native alpha>=32 support bounds exactly, including feet below that pivot (final front inset1; side6; back4). Sleep now uses min(11,max(0,64-bottom-.25)) directly as its sprite pivot, with no world-Y compensation.31 pivots adjust;9 elevated poses stay at11. `KohSpriteView.ActionsHD.HdPoseFrame` transfers normalized sleep pivots as already done for warming. No artwork, rects, PPU, frame timings, facing or actor/collision positions changed. No new per-frame processing/allocation.
Validation: Unity compile passed, current Console0errors0warnings; `Validation/KohCollapseGrounding/Validate.cs` passed40cels bothstyles and160 real PresentBody selections8directions including held final pose; alpha support and absence of inherited clearance checked. `Render.cs` produced12 GPU captures (before includes original world-Y lift, after corrected pivot), fiveHD views and oneClassic view, on opaque floor at56.25degrees. Captures show complete final silhouettes; the owner's precise screenshot scene was not reproduced. Art hashes in art-hashes.json; source backups Before/. Warming regression fixture was restored from an asynchronously overwritten earlier draft: reflection call, actual16x3 dimensions, empty padding and14/12/16 phase lengths; now passes48cels and42live selections. Bag32 regression passed. No Play Mode, build, saves or PlayerPrefs writes. CODE_INDEX regenerated; Graphify query attempted, uv trampoline unavailable. No class/dependency refactor requiring reindex.


## 2026-12-05 — First-floor walk, slower gate and familiar deployment (Codex)
User staging: close the gate more slowly, walk3gridcells inside, then normally summon familiars before allowing input. Later clarification: tutorial Kewne must remain walking/already deployed, including when the gate conversation is skipped.
New TowerGameController.ArrivalWalk.cs finds a bounded3step legal route from the threshold (forward preferred, turns around walls/creatures/traps/companions, no repeatedcells); interpolates approach and discrete segments without cutting corners. Entrance.cs updates Koh grid+ActorRecord before staging and Kewne's adjacent formation grid+ActorRecord when he walks; closes over1.4animationseconds instead.66, extends cutscene duration as needed, retains `_towerArrivalPlaying` through standard `SummonTowerEntryFamiliars`. If no legal3step route exists the helper safely stays at the threshold. Normal firstfloor seeds32 and tutorial had full3step routes. Tutorial destination now31,59 from edge31,62. Cinematic does not execute combat turns or auto pickup.
EnterTower sets familiarInBag for normal companions while starter Kewne (`_starterJoinedThisRun`, definition==Kewne) is kept outside. SkipKewneMeeting's dialogue/fade still skips conversation; EnterTower now always starts PlayTowerArrival, so skipped meetings also walk in with Kewne instead of leaving him in the bag/finishing the gate instantly. Existing stat initialization and flags retained. Bag deployment itself unchanged, sequential primary/reserve behavior still standard. No runtime Update allocations introduced; route allocated once per arrival.
Validation/TowerArrival: source backups, Validate.cs(synthetic straight/turn/occupied-cell routes, interpolation and starter+skip rule), Layouts.cs(actual tutorial plus32firstfloorseeds), Sequence.cs(real arrival coroutine3cases: nofamiliar, tutorialKewne+skip, storedprimary deferred to standard nested summon). Sequence keeps input locked until nested waiter, confirms3cells, monotonic slow gate and cleanup. Stored case validates scheduling, not complete live spawn; FamiliarBagJump/Sequence.cs4real Classic/HD completion/cancel regressions passed separately. No full live two-familiar arrival or visual scene capture; no Play Mode, save or PlayerPrefs writes/build. CompilePASS, Console0errors. Earlier isolated inactive AudioSource test emitted warnings; fixed test with active muted source and finalrun produced no new warnings (3 historical remained). CODE_INDEX473C#/366Python regenerated. Graphify query failed uv trampoline; delegated graph_explorer read existing GRAPH_REPORT/callflow; dependency graph not regenerated while CLI unavailable.


## 2026-12-05 — Notifier audio and old font import metadata (Codex)
The .ogg source contained80bytesofplainEnglishtext, notanOggstream. Local ../audio_cache/notifier.ogg contains10.3025s monoOpus audio; converted using portableffmpeg ../Tools/ffmpeg-portable/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe toVorbisq8 at samepath;notifier.meta/GUIDunchanged. FFmpegdecoded resultingstreamwithouterrors;UnityForceSynchronousImportreturnedvalid10.295986sclip454053samples44100Hzmono. LoadAudioData returns true but remains Loading while Editorstopped with backgroundpostprocessor; no audibleplaybackvalidation or claim of completedruntime decode.
Fontmetas LiberationSans version2 and WindowFont missingimporter(implicit1) upgraded by AssetDatabase.ForceReserializeAssets ReserializeMetadata; nativeEditorimporter alreadyv4. Existinglive spacing0padding1 names/fallbackreferences preserved;bothGUIDs unchanged. BothFontassetsload and HasCharacter(ã)true; before/afterliveimporterJSONidentical. Nofontbinarychanges. Backupsandreports Validation/ImportRepairs. Compileup_to_date;Console original3messages timestamp16:25 remained, nonewerrors/warningsafterreimport. NoPlay/build/save. Temporaryautomaticapprovalreviewusagefailureblockedfinalvalidationonce;usercontinuedandtoolsresumednormally. Graphifyqueryfailsuvtrampoline;noC#architectureedits/indexneeded.


## 2026-12-05 — Generic-house furniture atlas crops (Codex)
User screenshot of cabinet with oversized ornaments and table covered by picture-frame borders; clarified“generalbuilding”. General Store16preview did notmatch; Generic House23preview matchedbothscreenshots exactly. New TownInteriorScene.GenericFurniture.cs remaps onlypage22surfaces18/19(cabinets) and33/34/35(tabletop/apron/legs) in Interior_23_generic_house.208uniquevertices. Clean timberbelowpicturestrip atnativeUVx197..220,y195..209;cabinetfrontinsetx227..251,y132..146belowoversizedmetalornaments. OriginalUVsretainedforClassic, HDstyle swaps viaRefreshInteriorObjectStyle; hookinOnEnablebeforemeshcreation. Noatlasart/blob/manifest/GUIDwrites, nogeometryorcollisionchanges. Existing streamedmaterialstaysshared;noUpdatework. This is a presentation correction requested by user, not a claimed originalROMUVport.
Validation/GeneralStoreFurniture retains earlynamefrominitialgeneralstorehypothesis: Render.cs/room-before showstore16andarenotfinal;RenderGeneric.cs/generic-before-after.png arefinalhouse23comparison. PreviewSceneValidate208UVmaskClassicHD+verticestrianglesallcollidersPASS;GPUactualstreamedatlascomparison inspected. SourcebackupsBefore. CompilePASS;Console0errors4existingIL2CPPwarningsfromownerWebGLbuild,nonewfromtask. NoPlay/build/saves. Index474C#/366Python;Graphifyqueryfaileduvtrampoline,no dependencyclassrefactor.


## 2026-12-05 — Shared gift icons for shop gifts (Codex)
GeneralStoreIcon now routes all four GiftSubtype IDs (gift_cream11,gift_roses12,gift_hand_bag13,gift_ring14,kind12) through existing SuppliedItemSprite("gift_box") texture. They previously had no matching Town/GeneralStore asset. InventoryText roses icon changed roses->gift_box;theotherthreealreadyusedgift_box. Ground-item binding already aliasesgift_box->gift;no newfiles/copies. User“Rodas” interpreted as Roses/Rosas, the existing gift. CompilePASS, Console0errors0warnings;isolatedinactivecontroller8checks4gifts2styles storetexture+inventorynamePASS in Validation/GiftIcons/result.txt. NoPlay/build/save. BackupsBefore. Graphifyqueryfaileduvtrampoline.


## 2026-12-05 — Carpenter fence wood atlas crop (Codex)
Screenshot matches fence surrounding carpenter facade84,68. Original city materialpage8clut29769(front),29771(sides),29772(top) HD atlas usedmetalornament/rivet islands. New CarpenterFenceUv clones affected renderer mesh once, retains source/nativeUVs and HDwoodUVs; remaps208verticesonlywithinworldloteX79.2..88.8,Z65.9..69.8,Y0..1.26 to cleanwoodnativeUVx36..59,V195..220. SubscribeAssetMode forClassicrestoration;cleanup restores source anddestroys ownedmesh. NoUpdateallocations;nofacespositionsnormalscolliderschanged; noatlasblobs/manifestsedits. BuildTownMap hookaftervegetation/doorsandbeforeTownExteriorArtView so subsequentgeometryreplacementsdon'tinvalidatebinding.
Validation/CarpenterGate/ValidateRender.cs: instantiatecityassetinactive,realworldtransform,208UVmaskClassicHD+verticestrianglesPASS. GPUfrontfencecomparison actualTownCapturedmaterials+sharedstreamedHDatlas showsoriginalmetalringsleftandwoodenboardsright. FirstfixtureiteratedMesh.verticespropertypertriangle andloadedallcityHDatlases, causingEditorstall/60stimeout; itcompletedandcleanedup. Fixedfixture cachesworldvertices,loadsHDonlyvisiblesurfaces, recalculatespreviewbounds andresolvesTownCapturedmaterials;lasttakes~3s. Blank/whiteintermediaterendersnotfinal. Console0errors0warnings,compilePASS, noPlay/save/build. BackupsRetailTown.csBefore;resourcepathsandGPUatlases saved. Index475C#/366Python. Graphifyqueryfaileduvtrampoline;smallindependentcomponent,nodependencyrefactor.

- [complete] 2026-12-05 — Pavimento ao redor das casas unificado com estrada: TownGroundDetail.cginc elimina mistura residual20% do desenho nativo nos pixels neutros do pavimento (pavement*.8 -> pavement). Mesmo padrao mundial/escala/alinhamento, grama e fachadas preservadas pelos filtros existentes; somenteRedesigned. GPU ilha real page13clut30146 UV192.5..223.5/128.5..159.5 inspecionada em Validation/HousePaving/before-after.png; shader sem erros, compilePASS/Console0erros0warnings. SemPlay/build/saves. Tentativa inicial page11 descartada antes da entrega; somentecginc temmudanca runtime final. Graphify query falhouuvtrampoline.

- [complete] 2026-12-05 — Cristal do Vento impede acoes de familiares/inimigos: ScheduleInventoryAction recebe windCrystal apenasCrystal/subtype3, aplica consumo/efeito valido antesdeCommitTowerTurn e iniciaStartReturnMagic diretamente. SemAI/movimento/ataques/custosMPdo turno; uso impedido porstatus continua caminho normal. Outrositens e retorno porfruta preservados. CompilePASS/Console0erros0warnings; Validate.cs testa ramo antesdeplanejar, efeito falho semturno, busy e itemnormal. Animacao de sucesso naoexecutada emfixture/semPlaybuildsaves. Validation/WindCrystalTurn backup/result. Graphifyquery falhouuvtrampoline.

- [complete] 2026-12-05 — Erva medicinal/Pita/BigPita bonus feedback: ApplyInventoryEffect compara MaxHp/MaxMp antes/depois e acrescenta log [unidade] aumentou vida maxima/MP maximo em1, somAttributeIncrease616 (fonte decomp use_item_to_increase_attack.c). Erva de loja subtype15 compartilha bonus de vida cheia, recuperacaoParam preservada. Sem aviso falso quando parcial/limite255. CompilePASS; fixture10casos full/partial/cap PASS,Console0erros0warnings. Validation/ItemStatBonus Before/Validate/result; som naoouvido/semPlaybuildsaves. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Ghosh duelo torre HD/apoio: SpawnActor speciesGHOSH agora aplica RetailResidentBanks gh o sh (bankgosh) com swapHDstreamed/nativo, como visitantecidade. RetailTownResidentSpriteView FloorAnchorOffset=-.55 compensa CellPosition centralizado semmudarcelula/colisao; filaMonsterSpriteAction ignora viewdesabilitada para naoreativar spriteclassico sobreHD. Locomotionusa residentview. CompilePASS/Console0erros0warnings; ValidateSpawnActor real2estilosPASStexturaHD/offset/semviewconcorrente. Validation/GhoshTowerHD Before/Validate/result. SemcapturaGPU/Playbuildsaves; clipsdecombateHDdedicados nao criados, usa banco de residente existente. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Inventario mostra saldo ao lado da contagem: Inventory.cs cabecalho Itens/Familiares n/20 seguido de _gold G, usando texto ajustavel existente para reservar Ordenar/configuracoes. CompilePASS/Console0erros0warnings;semcapturaPlaybuildsaves. BackupValidation/InventoryGold. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Nico doacao fonte mostra marcador ouro: ShowMoneyHud CornerHud habilitado ao falarcomnico retratoscoleta2/contagem3; reusa placatopodireitoicone/saldoHudGoldText atualizado. Fixture4estados coleta/contagem/neutro/fechadoPASS;CompilePASSConsole0erros0warnings. Validation/NicoMoneyHud Before/result;semPlaybuildsaves/captura. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Koh banhoHD: BuildHomeBathScene usavaPNGnative diretamente eignorava KohActionsHD/bath. Agora AssetMode carrega atlasHD576x864, PixelScale3 conserva tamanho;SetHomeBathPose recorta288 emvez96 apenasHD. Classicnative preservado. Fixture12poses2estilos3casasPASS atlas/recortes/escala;compilePASS. Validation/HomeBathHD Before/Validate/result;semPlaybuildsaves/capturaGPU. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Engrenagem centralizada: CornerHud DrawCornerSettingsButton desenha icone18 pelo button.center-9 nosdoiseixos (antes margem3 no26,deslocamento1px). CompilacaoPASS;semPlaybuild/captura. Graphifyqueryfalhouuvtrampoline.

## 2026-12-05 — Icones de status HD
Criados via ImageGen estrelaXP amarela, coracaoHPvermelho e cristalMPciano transparentes; fontes e prompts ArtExperiments/StatusIconsHD. Instalados64x64 Resources/Reimagined/Tower/Familiar_*.png com metasnovas. Classic intacto. Editorparado validou6loadsAssetMode: nativoXP8x8/HPMP7x7 eHD64x64. Preview inspecionada, semPlay/build. Eval inicialmente bloqueado por revisao automatica temporariamente indisponivel por limite; retomada executou normalmente.

## 2026-12-05 — Flores externas ligadas a folhagem e terra nos canteiros
Novo TownFlowerStems partial acrescenta92caules combinados verdes para flores branca/rosa/amarela, dedup bounds por quad, suporte acima do chao. Novo TownPlanterSoil cobre somente interior de13tampos page11clut29261/62,y.5,UV128.5..159.5 comterra procedural/raizes (NaturalSurface kind4), inset.12tile preserva borda. Primeira hipotese y1page8 era folha e foi descartada aposGPU; resultado final correto. HooksaposApplyTownFlowers,HDonly;Classic,mesh/UVnativos/colisores intocados,semassetsdeimagemnovosdownloads. CompilePASS/Console0erros0warnings. FixturePreviewRenderUtility Classic0extras/HD78soilvertices3220stemvertices,92stems/13tampos; trescapturasGPU inspecionadas Validation/FlowerStemsSoil. SemPlay/build/saves. Index477C#,Graphifyfalhouuvtrampoline. Fila anterior permanece aberta noHANDOFF.

## 2026-12-05 — Kewne nao herda salto na cidade
UpdateTownKewne (Camera.cs) agora subtrai _townJumpHeight da ancora vertical copiada deKoh. Preserva altura do terreno/plataformas eoffset.30 de voo, acompanhamentohorizontal eFace. Ambosestilos. CompilePASS;Editorparado actualUpdateTownKewne6amostras (terreno0/2 e saltos0/.9/1.8) alturaKewneconstantePASS. Console0erros0warnings. SemPlay/build/saves. Graphifyqueryfalhouuvtrampoline. Mudancaumaexpressao,semrefatoracao.

## 2026-12-05 — Selfi piscada variantes0/1 sem manchas
QuatroretratosHD frame1/2 variantes0/1, ImageGen editaolhos ePackEyes.ps1 copiaapenas2retangulosoculares comfeather4px/alphaoriginal. Pixelchecks confirmam corpo/cabelo/silhueta/todos pixelsforadosolhos identicos. Frame0/Classic intocados. Accepted eValidation/PortraitPngs sincronizados,4blobsDXT5reconstruidosencoderexistente,mips/orientacao/dimensoespreservados. ArtExperiments/SelfiBlinkCleanup contem fontes,prompt,scripts,backups,eyes-before-after.png evalidacoes. Editorparado4indexedkeys/GZip/mipchainbytes/DXT5uploadPASS,compileup_to_date,Console0erros0warnings. SemPlay/build/saves. Graphifyqueryfalhouuvtrampoline.

## 2026-12-05 — Despertar por derrota nao emenda manha da Weedy
Causa confirmada: WreathWakeUpStory(!survived) passava como callbackfinal WeedyHomeReply Getup/Yup/Pp e{name}Yup. Removido callbackapenasdesse ramo; 5falasdaWreath preservadas,escolhadevisitantes eWeedydespertarnormal intactas. StoryAsk ja substitui _storySpeaker/_storyChoices,portanto nao foi criado estado/cleanupglobal. Validation/DefeatWakeDialogue/Validate.cs executa5paginasrealmethod Editorparado comcallbackantigoprecarregado,confirma speakersempreWreath,terminalnull,antigonuncainvocadoPASS. CompilePASS/Console0erros0warnings;semPlaybuildsaves. BackupBefore;Graphifyqueryfalhouuvtrampoline.

## 2026-12-05 — Item actions ciclico
HandleTowerInventory em Inventory.cs agora usa wrap na selecao doscomandos: primeiro+cima=ultimo,ultimo+baixo=primeiro. Mesmocaminho teclado/controle remapeados eacoesfamiliar. Lista vaziafecha submenu evitando modulozero. Cursor/confirmar/cancelarpreservados. CompilePASS. SemPlay/build/saves ou testeinterativo; alteracao localsemnovaclasses. Graphifyqueryfalhouuvtrampoline.

## 2026-12-05 — ChangeAI ordem eKewnePreferMagic
Ordemapresentacao FamiliarAiMenuOrder:Wait,Follow,MixMagic,Support,Direct,Aggressive. Desenho/numeros1..6/atalhos/navegacaodirecional mapeiammesmaarray. Enum persistido mantem1Wait2Follow3Support4Direct5Aggressive6MixMagic,evitasavemigration. OrdersFor novoKewne(especie) iniciaSupport/display4; RestoreFamiliarOrder preservaescolhas explicitas salvas. Outrosfamiliares Direct inalterado. Rotuloingles Stay. CompilePASS;ValidateEditorparado6posicoes/defaultKewne/navegacaoreal3-4/6save-restoreroundtrips/defaultPulunpaPASS. Validation/FamiliarAiOrderBefore/result. SemPlaybuildsaves. Graphifyqueryfalhouuvtrampoline;indiceatualizado.

## 2026-12-05 — Ordem real Koh familiares monstros
Pedido explicito troca turno antes simultaneo. SequentialTurns partial+CommitTowerTurnPhase separamKoh/Familiars/Monsters;cadafaseaplicaefeitos/remove mortosantesplanejarproxima,impedindogolpes/custosMPdequemmorreuantes. CoremovementintentWait preservaocupantes. Mistura ligadaataqueKohmantemacaoacoplada;familiarnaorepeteacaoordinaria. Tickstatus/veneno/vitais/terreno/reforcos/conclusaoandarapenasfinal,contadorpublicoumacomandaKoh. Bag/fusao/ovo callbacksfinalpreservados;inspecao/runflagsmantidos;Cancelreseta. RemoveGenerated segura emEditor(null/DestroyImmediate) semmudarPlayer. CompilePASS;5casos37checksEditorparado +SmokeMaxDelta+WindCrystal+FamiliarAIOrderPASS. FixtureinicialemitiuerrosEditorDestroy/coroutinesinativas;fixtureslogicascorrigidasnaoapresentamhitFX,ultimarodada0novoserroscursor2141+. SemPlay/build/saves/suitePlayMode/cenafulllivecombate2familiares/todasmagiasespeciais. Validation/SequentialTurns READMEexplica limites/backups. Index478C#,Graphifyfalhouuvtrampoline/callflowdelegado. Naoalegaordemretailbitexata.
`n## 2026-12-05 — Wind Crystal upright departure`nKohSpriteView.ReturnPose.cs selected prone/get-up columns0..4 from the extracted bank before its upright column5 (confirmed contact sheet). Return now holds upright cel5 while ReturnMagicShow handles ascent/dissolve; deliberate presentation correction, not claimed as exact retail frame port. Native/HD images and teleport timings untouched. Compilation passed. Validation/WindCrystalPose/Validate.cs:1024 real prefab frame selections across both styles/eight directions/64ticks and release passed outside Play; no full gameplay/build/save writes. Graphify query unavailable (uv trampoline).

## 2026-12-05 — Picket behavior audit
Compared local retail select_creature_action_and_target, roll_actor_flag_once, move_eligible_item and movement/recovery theft callback against EnemyTheft/Movement/SpeciesActions. Findings and limitations in Documentation/PicketBehaviorAudit.md. No runtime changes: retained previously requested walking escape/cornered attack. Flagged Quick second-step-only implementation; full retail action scheduler needs separate tracing. Compile up to date, Console no errors/four existing warnings; no Play/build/save writes. Graphify unavailable uv trampoline.

## 2026-12-05 — Auditoria de comportamento de todos os monstros exceto Picket
Comparacao estatica contra seletores/callbacks NTSC-U locais, 46 especies1..47 exceto0x20, mais atores/boss/obstaculos separados. Documentation/MonsterBehaviorAudit.md contem matriz completa, C1..C7 e S1..S20, distinguindo adaptacoes e detalhes nao certificados. Achados: magia comselector simplificado, sono10%8..40 versus factories50%32..63/Naplass normal sempre, awareness nao limpo porblind, MPfracionario, clampKewne ausente, Volcano1/6vs1/32, Tyrant/Killer/Golem/Stealth provisoria, Garuda alvoimune vermelho impede azul, Manoeva condicoesalteradas, Barongdistribuicaoplana, Pulunpa especialcondicionalausente, Glacier/Saberobstaculosparciais. Kraken flags nao certificados; nao reportarbug semmapearbits. Nenhumaalteracao runtime ou restauracao deadaptacoespedidas. Validation/MonsterBehaviorAudit:27hashes,42amostrasfactorysono,cobertura46IDsPASS; Validate.cs preparada por csharp_builder naoexecutada(EditorPlay). Compilacao atual semfalha; nao solicitada recompileemPlay. Console possui errohistoricoseq2141 dafixtureSequentialTurns,semnovo desta auditoria. SemPlaycontrol/build/saves;Graphifyuvtrampolinefalhou.

## 2026-12-05 — Cerca Monster Shop: altura da colisao igual ao mesh
Tools/build_town_stone_walls.py passa a incluir page_8_clut_29583 (enclosureX25..35Z63..70). Antes nenhuma superficie era extraida e heightmap1 era terrenoimpassavel; agora56faceshorizontais topY1 reproduzemcapmesh,27amostrasgroundrestauradas0. town_stone_walls.json regenerado; demais621faces/54steps/198bridge/36props egroundanterioresintactos. Validacaooffline56caps/280samplesfootprintPASS;gapporta30,69.75preservado. Ambos estilos reusamcolisao. NenhumC#runtimealterado,nova compilacaonaonecessaria;EditorPlay,naocontrolado,semfixtureemcena/build/saves. Consoleerrohistoricoseq2141SequentialTurns anterior,semnovoda tarefa. Validation/MonsterShopFence backups e2JSONresultados. DadoscacheadosLoadTownWallSurfaces exigemreiniciaraexecucaoatualparaabsorveralteracao. Indiceatualizado,Graphifyqueryuvtrampolinefalhou.

## 2026-12-05 — Vivian variant0 frames0..2 Accepted -> Redesigned
Sincronizacao verificada e reconversao DXT5mipchain comencoderexistente,flipY/alpha bleed;Accepted1254square->runtime1256square conformemanifestexistente. Fontes emValidation/PortraitPngs identicasAccepted;3blobs reconstruidos tinham payloaddescomprimidoidenticoaosanteriores,portanto foramrestauradosbytesgziporiginaisparaevitardiffsomente timestamp. Resultado:os3retratosjaestavamcorretamenteinstalados. Classic/placeholders/metas/manifestintactos. Validation/VivianPortraitInstall install.py,Before,result.json registra3hashes/comparacoes. SemC#novocompilacao/Playcontrol/build/saves;EditorPlayimpedeGPUfixture,semnovosConsoleerrors. Graphifyuvtrampolinefalhou.

## 2026-12-05 — Clinicas: colisores de camas/mesa ajustados
InteriorColliders.cs somente listas0f/10 ajustadas a geometry.json (camas surfaces27/24,mesa33,cadeira26..30). Remove blocosdeslocados/longos nasareasvazias:clinica1direita2x5->2x3;clinica2mesa4.5x3.5->3x2+cadeira1x1;8camasampliada comcontorno2x2/2x3. Paredes/elevacoes/arte/outrasroomsintactas. Offline104decktriangles+20footprintsamplesPASS;EditorValidate2rooms8walls14furniture12blocked9freePASS;Integration24TownPositionOpencomrealgeometry/heights/recoveredfurniture/radius.30PASS. Compileup_to_date depoisreload,semnovosConsoleerrorsdesde2167(2historicos). Usuario saiuPlay; nao controlada partida/saves/build. Validation/ClinicColliders Before,Validate,Integration,JSONresults,README. Initialsnippetexpressioncompileerrorcorrigidosemerronojogo. Indiceatualizado;Graphifyqueryuvtrampolinefalhou.


## 2026-12-05 — Valores de IA confirmados substituem provisórios

Aplicadas correções documentadas em Documentation/MonsterAiCorrections.md: sono50%/Naplass sempre32..63, exaustão fraçãoMP, mínimoKewne primeira torre, cegueira, chances únicas por ator, Volcano1/32, metadados originais de magia/gate1/4/distância1, alvosGaruda/direcionais, multiplicadoresTyrant/Killer/Saber removidos, LuckKiller255 temporária, Golem físico/custo8 semduplicação, obstáculos4tipos, Quicktalento, Barongcategoria/subtipo/flags originais. FontesSLUS RAM0x8006DE24/0x80073414 extraídas por nova ferramenta. Picket/pedidosanteriores preservados. Auditoria retifica alegação anterior de chances por turno.

Validate17134checks/4096Barong e regressõesSequential37/WindCrystal/AIOrderPASS Editorparado;compilePASS. Fixturesiniciais tinhemerrosdeexpectativa(slotsono3,colunaefeito1,ceil32/16=2), corrigidos; regressãoisolada semtowerRun revelougateusandoRNGnulo, corrigidoviaRollActorRangefallbackexistente. SemPlay/build/saves. Restamportsmecânicosdescritosnomesmodoc (Quicksegunda decisão,Tyranttransformação,Stealth/UBoat/Manoeva/Pulunpa etc); não alegarparidadeintegral. BackupsValidation/MonsterAiParity/Before. Graphify indisponíveluvtrampoline;indiceatualizado.

## 2026-12-05 — Apresentacao dos turnos sequenciais mais rapida

- [complete] 2026-12-05 — Pausasdos turnos reduzidas: Koh preserva duracao; fasesfamiliares/monstros usam50% dotempo anterior, semespera quandoatoresparados/semacao. Efeitos/mortes/contadores continuamresolvidos. Movement/SequentialTurns;6casos40checks+Smoke+WindCrystalPASS Editorparado;compilePASS. Walk+follow<=245ms antes320ms,medidaisolada Validation/SequentialTurnPacing/timing.txt. SemPlay/build/testevisualdepartida. Theft/throw/FX mantem seus limites;thrownEggs conservadoramenteexigemfase. Graphifyuvtrampolinefalhou. (Codex)

Causa: tres fases usavam duracao completa mesmocomStay/sono/bloqueio. Agora SequentialPhaseHasPresentation consulta movimento,acoes,danos,magias,filasespeciais;silentphase efinalizadaimediatamente pelo mesmoresolvedor. Nao usafloatMaxValuepular (queforcariatodasfases). Movement reduz50% aposhopstretch,antesminimotheft;voodearremesso continuacomduracaopropria. FaseKohinalterada. BackupsValidation/SequentialTurnPacing/Before. TesteantigoesperavaStayocuparfase;atualizadoparachecarpassagemimediatasemdanoprecoce. Novotestecronometrado1msticks. Contadores/mortesrespeitados40checks. SemmedidarealtimeWebGLoudeFPS.


## 2026-12-05 — Caminhada conjunta e prioridade de comandos
Koh e ambos os colares interpolam juntos em passos comuns; monstros planejam depois da equipe chegar. Combate/comandos/confusao/entrada em armadilha conservam fases para resolver mortes antes da proxima acao. QuietStepFactor .65->.5; monstros distantes resolvem movimento logico sem espera visual, mantendo counters/vitais/AI. Raio Chebyshev5 inclui Koh/destino/familiares e e rechecado aposplanejar inimigos: aproximacao e efeitos mantem animacao. Blue collar parado nao exige pausa. Movement.cs/SequentialTurns.cs; PartyWalking5casos424checks e Sequential6casos40/Smoke/WindCrystal PASS. Passo seguro medido .081s versus .245s anterior emticks1ms, nao benchmarkWebGL. Detalhes/backups Validation/PartyWalking; sem Play/build/saves.

TryCastSelectedMixMagic agora bloqueia qualquer ordempendente diferente de Assist antes de gastarMP/efeitos. Seletor de ataque ja respeitava ordens; reforco e no executor compartilhado para nao haver bypass. FamiliarCommandPriority200checks PASS:6ordens2colares2IAs, turnos reais4tipos,MPumaacao,AIpreservada,outracol independente eMixmanual/auto. baseline.json demonstra bypass apenas porinvocacao direta doexecutor, nao reproinputao vivo. Documentation/FamiliarMagic.md atualizada. CompilePASS/Consoleatual0erros0avisos,Editorparado. Graphifyremoto consultadografo antigo; query/updateCLI falhou uvtrampoline;CODE_INDEXregenerado.


## 2026-12-05 — Grama residual abaixo da Fortune Teller
HalWell copiava tile(27,87), pertencente a fundacao marrom do poco. Remocao ampliada de2x2 para4x4(24..28,86..90), somentechaoexterno/volumeoriginal; fonte limpa(28,87)page13clut30145 UVx.5..31.5/y.5..31.5.32triangulosreposicao; ground25samples0. OfflineOBJ152facesrawPASS,atlasnativoinspecionado; original8degeneradas sugerem144importadas. Backup/result/fixture emValidation/HalWellGrass. Pipeline editorstatus/eval/recompile/setautotick expiram; compilacao nova efixturependentes. SemPlay/build/saves. Indiceatualizado;GraphifyCLIuvtrampolinefalhou,graph_explorerconsultougraforemotoantigo.


## 2026-12-05 — Apoio HD dos residentes dos minigames
Os bancosArcadeBoy/Girl,CasinoLoser/CasinoGambler/RouletteAttendant/CasinoBroke copiavam pivots da embalagem nativa; alphaHD tinha ate22.5px abaixo do pivot. Toolnova fix_minigame_resident_grounding.py medealphaDXT5>=32 do mip0 e escreve framePivots126 com.5pxclearance,sem mexer nos pixels,clips,timing,escala,posicoesouClassic. Spriteviewruntimejaaceitaestecontrato. ArcadeGirl eRouletteAttendant ganhamJSONproprio(.meta geradoEditor),doisaliasestextuaisremovidos;CasinoOldMan permaneceinalterado. Reaplicar ferramenta depois de regenerar/streamar os bancos para restaurarcalibracao.
Offline126quadros;Validate.cs instancia RetailTownResidentSpriteView real com atlasDXT5 decodificado e verifica apoio126PASS. AtualizacaoAssetDatabaseRefreshnecessaria:primeirasfixtures usaram cacheantigo;aposrefreshPASS. CompilacaoPASS/Console0novoserros,4warningshistoricosIL2CPPdousuario;semPlay/saves/build/capturaGPUpartida. GraphifyCLIuvtrampolineindisponivel;indice regenerado.
AconexaoUnityvoltouaposbuilddousuarioconcluir. GramaHalWellpendente tambem validada:144facesimportadasremovidas,32triangulosgrama,UVslimpos e idempotenciaPASS;semcapturaGPU.


## 2026-12-05 — Bordas dos buracos das toupeiras e pistas do boliche sem z-fighting
Analise de intersecao de triangulos coplanares confirma45pares noArcade09 e64noalley0c, incluindoquadsopostos triangulados por diagonais diferentes(nao detectados porhashduplicatas/centroides). NovaTool fix_arcade_edge_overlaps.py subtrai cobertura coplanar em2D:prioriza faces menores de detalhes,recorta paredesmaioresinterpolandoUVbaricentrico e eliminafacesinteiramentecobertas. Arcade22triangulosafetados/4removidos,alley32removidos. MalhasfonteJSONcorrigidas ambosestilos,verticesoriginaisconservados e novosapenaspara recortes;alturas/colisoes/logica/atlasintactos. Reaplicar ferramentaapos regenerar geometria.
FindOverlaps.py confirma0pares nos2locaisaposfix,segunda passagemdaTool idempotente/hashidentico. Editorparado abre2previewscenes econfereMeshcontraJSON;GPUantes/esquerda-depois/direita inspecionado semnovosburacos(texturasnativas). Captura inicialpreta porcameraemPreviewScene descartada,sucesso viaPreviewRenderUtility. SemPlay/saves/build/testevisualemmovimentoWebGL. Console0novoserros,4avisosdebuildanteriores. Validation/ArcadeEdgeFlicker backups,resultados,capturas,ValidateRender.cs. Arcade2a possui14pares emoutrasparedesnaotratadosnessatarefa. GraphifyCLIuvtrampolinefalhou;graph_explorerconferiufluxografoantigo;indiceatualizado.


## 2026-12-05 — Mesas e armarios compartilhados corrigidos
AcorrecaoGenericFurniture anterior estava limitadaInterior_23_generic_house,porem usuarioaindavia osmesmosmotivos nas copiasdosgenericbuildings(1c confirmadoGPU). PrepareGenericFurnitureUv agora detecta os5materiaisdedicadospage22clut29321/29322/29324/29325/29326 emqualquersalaemvezdeexigirroom23;retornaantesdealocar senenhum presente. RemapeamentodeUVexistente retirafaixadequadrosdotampo eornamentosmetalicosgigantesdoarmario;Classicrestauraoriginais. Nao alteraatlas/blobs/shaders/colisao/posicoesgeometricas.
CompilePASS;fixturesrealpreview1c e23 validam208UVcadacommascaraexata,Classic/HD,vertices/triangulos/colliderspreservados. CapturasGPUfullroom eclosearmarioantesdepoisinspecionadas,Validation/SharedFurnitureWood. SemPlay/build/saves;naotestadasvisualmente todasoutrassalas comosmesmosmateriais. GraphifyCLIuvtrampolinefalhou;indiceatualizado.


## 2026-12-06 — Fortune Teller decor, stone well rim and red interior plants (Codex)
Fortune: the dedicated captured material page_181_clut_28800 contains exactly 20 triangles: 8 orange glow-card triangles and 12 side-window cover triangles. SeparateFortuneLampGlow now removes this surface rather than creating an additive submesh. Both art modes; all eight other surfaces compare exactly with captured JSON. Validation/FortuneDecor/before-after.png GPU inspected; chandelier bowls and lattice remain. Source backup in Before.
Well: TownWellRimUv copies town mesh once, detects page_137_clut_28736 horizontal y=.5 well-rim island UV x0..32/y129..144, maps only these 216 vertices to the existing grey stone crop x1..30/y147..158. Selects exact native UV in Classic, corrected UV in Redesigned. No new downloads, pixel changes, collision or geometry change. Hook beside CarpenterFenceUv. Validation/WellStoneRim/ValidateRender.cs PASS exact Classic restoration + unchanged vertices/triangles, before-after GPU inspected. The initial bright column crop was rejected during review and is absent from final code.
Red plants: new ImageGen leaf-cluster/flower transparent atlas packed 1024x512 with mipmapped DXT5 imports; TownInteriorScene.RedPlants applies _PlantKind/_PlantRect to dedicated leaf29131 and flower29132 materials and soil29005 cap. InteriorObjectSurface samples alpha and shades soil only on upward cap, preserving ceramic sides. Classic resets kind0 and original shader. ArtExperiments/RedInteriorPlantsHD holds source. Validation/RedInteriorPlants/Render.cs produced Classic/HD closeup; inspected transparency, red petals and brown soil. Compilation succeeded and final Console ground truth 0 errors/0 warnings. No gameplay, saves or builds touched. Graphify query failed uv trampoline; code index regenerated. Prior temporary approval quota failure no longer occurred on resumed validation.

- [complete] 2026-12-06 — Barracas afastadas1tile: camisetas/vendedor center_pop (72,75)->(73,75), esquerda na camera cidade yaw180;bolinhos ancora(37,55)->(36,55),direita. VendedorShin,arte,TownObjectinteracao ecolisao derivadosmesmo centro;camisetasview/colliderseguemvendedor. FountainTownspeople/OctopusDumplingStall/TshirtStall;ClassicHD. CompilePASS;semPlay/build/saves/capturavisual. Backup Validation/StallSpacing/Before. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-06 — PlantaFortuneTeller semfundopreto nasfolhas: page149clut28736 ilhaUV64.5..95.5x64.5..95.5 usa recorte local RGB/alpha>.065 noInteriorObjectSurface (PlantKind4). Nao altera pixels,vaso,mobiliarioouClassic. TownInteriorScene.RedPlants.cs atribui apenasInterior17. PreviewGPUantes/depoisinspecionado Validation/FortunePlantAlpha/before-after.png;compilePASS Console0erros0avisos. SemPlay/build/saves. Backup Before;Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-06 — ArmariosGeneralStoreInterior16:superficie9page21clut29062 amostrava painelbronzecomcirculos,UV96.5..127.5/96.5..127.5. PrepareGenericFurnitureUv remapeiasomenteHD para portasdemadeira x.5..31.5,mesmoY(-96pxX). Outrosmoveis/Classic/geometriaintactos. PreviewGPUantes/depoisinspecionado Validation/GeneralStoreCabinet;compilePASS Console0erros0avisos;semPlaybuildsaves. Backup Before;Graphifyqueryuvtrampolinefalhou.

- [complete] 2026-12-07 — Commit do projeto sem ArtExperiments: pasta removida apenasdoindiceGit (arquivoslocaispreservados), .gitignore mantemexclusao. Perfisnavegador/playerslocais Validation/UnityPlayCrashDiagnostic, AssetBundles Validation/WebDeferredResourcePacks e ProjectSettings/*.before-diag tambemexcluidos dopacote. Codigo/assetsruntime/docs/fixtures restantes incluidos. Semreescreverhistorico/remotopush. CompilacaoEditor nao repetida(tarefaGit;pluginUnityindisponivel),ultimasalteracoespassaram2026-12-06.

- [complete] 2026-12-07 — Auditoria/limpeza dos4commitslocais: ab327c9 haviaintroduzidoArtExperiments(20150arquivos) eValidation(69939);dc9950c adicionou409Validation. Recriadas4arvores semambasaspastas,sobrebase1f59145confirmadacommainsRemoto. Codigo/assetsdemaispreservados,arquivoslocaisintactos,ignoreambas. Backup refs/backup/before-art-validation-cleanup. Sempush/forcepush. Evidencia local Validation/GitCleanup/report.json e mapa de hashes;verificacao automatica4trees eparidadedemaispaths.


## 2026-12-07 — Automatic mobile controls

RuntimeDeviceProfile detects native handhelds and WebGL phones/tablets (including iPad desktop UA through MobileDevice.jslib). MobileControlsOverlay builds a safe-area uGUI Canvas with official Input System OnScreenStick/OnScreenButton; MobileGameInputDevice isolates touch from physical gamepad overrides. TowerGameController.MobileInput binds all existing gameplay/menu/camera actions; InputBindings displays touch labels and accepts mobile-only input. Menus retain raised navigation/confirm/cancel; underlying IMGUI ignores pointer events on controls. Focus/pause resets both official shared state and virtual device, preventing stuck buttons. No changes to desktop defaults or saves. See Documentation/MobileControls.md.

Validation/MobileControls: compilation PASS zero errors/warnings, isolated InputTestFixture eight checks PASS (simultaneous buttons, movement, independent device, menu mode, focus loss, teardown), JS seven profiles PASS, GPU portrait/landscape previews inspected and overlapping camera/face buttons corrected. Initial fixture SendMessage triggered ShouldRunBehaviour assertion in Edit Mode; replaced with reflection, final run passed without new assertions. Console retains historical fixture assertions and two package UAC0009 warnings; not cleared. No Play, owner saves, physical-device gameplay or new build. Graphify query/update attempted, unavailable (uv trampoline canonicalization failure); CODE_INDEX regenerated, 484 C# scripts. Package manifest/lock and tinified.zip.meta changes already present were left intact.


## 2026-12-07 — Device Simulator touch detection fix

RuntimeDeviceProfile originally queried host Application/SystemInfo, so desktop remained non-mobile in Simulator. Now uses UnityEngine.Device wrappers; MobileControlsOverlay aliases Device.Screen for safe area/dimensions. MobileInput refresh can create/remove overlay when Game/Simulator switches after initialization (Editor only); BindTouch checks existing path to avoid repeated bindings. Native/WebGL detection behavior retained.

Compiled PASS zero errors/warnings. Actual active Simulator read nativeMobile=false versus simulatedMobile=true; isolated inactive controller creates overlay through Refresh and preserves exactly16bindings for3recreatecycles, PASS. Existing eight input checks PASS, no new Console errors; old test assertions kept. No Play/build/saves. Evidence Validation/MobileControls/{SimulatorBefore,SimulatorInspect.cs,SimulatorValidate.cs,simulator-result.txt}; Documentation/MobileControls.md updated. Graphify query unavailable uv trampoline; small targeted correction, no class refactor.


## 2026-12-07 — Tower automatic pickup restored

Sequential phase transitions overwrote _playerFrom with Koh's arrived position before final CompleteTowerCell, so CheckGroundItemOnArrival rejected every normal step as stationary. BeginSequentialTowerTurn now retains _towerTurnPlayerFrom once per player command; arrival pickup uses this origin. Per-phase snapshots for interpolation/traps remain intact; existing inspect, discarded-underfoot and inventory-capacity rules preserved. Movement, SequentialTurns and GroundItems changes.

Validation/PickupLog/Pickup.cs: actual turn/walk through phases picks up once, starts pickup view, proves phase origin differs from command origin, waiting on discarded item leaves it, full inventory leaves item; 12 checks PASS. PartyWalking regression5cases424checksPASS. No Play/saves/build. Compile zero errors/warnings, no new Console errors. Graphify query unavailable uv trampoline; index updated.

## 2026-12-07 — Log expiration: 8 seconds without messages / 6 seconds without input

_messageStackActivity now records new messages only; town movement and all turn phases no longer extend it. Separate _messageInputActivity records held movement, keyboard, pointer, touchscreen and mapped gamepad/mobile actions through TickMappedInput. Log clears on either8seconds since last line or6seconds since last input; a newly arriving line gets a fresh reading window even after long inactivity. Existing dialogue-clears-log and protected offer/dialogue UI unchanged. Uses unscaled clock, no loop allocations.

Validation/PickupLog/Log.cs eight checks PASS: active movement cannot extend beyond8s without messages; idle timeout6s; new message resets reading window; input never resurrects cleared history. CompilationPASS/Console no new errors. No gameplay/physical device test. Backups in Before; CODE_INDEX regenerated.


## 2026-12-07 — Mobile menu/choice taps and Kewne name confirmation

MobileInput captures InputSystem primary-touch release, Simulator mouse fallback; shared PointerButton consumes in scaled GUI coordinates. Native mouse callbacks mark token consumed too; one tap cannot trigger underlying continuation. Overlay BlocksScreenPoint excludes virtual controls without allocating Event in Update. DrawContinuePrompt expands mobile continuation to free screen; plain resident/object/visitor dialogue supports same behavior. Choices and text editing retain explicit selection; bath pointer-down handler preserved without duplicate release. Existing keyboard/gamepad behavior retained. Tutorial.cs Kewne Naming replaces page-corner-only confirmation with right-side Confirm/Confirmar button, separate textfield and10unitgap; mobileOK also accepted.

CompilePASS zero errors/warnings. Validation/MobileTaps/Validate.cs isolated EditorWindow GUI15checksPASS: scaled shared menu hit, actualchoice row, actualcontinueanywhere once, disabled/stale handling, namingfieldnotconfirm/namebuttonadvances preservingtrimmedname. Capture.cs10checksPASS actual InputSystem touch begin/end andconversion,15buttons+stick/focus/teardown regressions. No gameplay/Play/saves/build/physicaldevice test. Graphifyquery unavailableuvtrampoline; delegated graph explorer hit provider usage limit (no findings), root completed direct mapping. Documentation/MobileControls.md and CODE_INDEX updated. BackupsValidation/MobileTaps/Before.


## 2026-12-07 — White town flower edge cleanup and petal relief

TownCaptured URP/Built-in now clips white HD petal alpha at.24 (previous.01), rejecting weak edge fragments. White material variant3 additionally clips near-black backing by maxRGB<.065, leaving normal green leaf shading. TownFlowerDetail supplies shallow cupped corolla/raised petal relief lighting in flower-local UV, preserving white/yellow art. This is shading for perceived volume, not new3Dgeometry. Native Classic variant0 and pink/yellow variants bypass changes; no raster/assets/metas/colliders changed.

Evidence: source WhiteFlower.png contained zero visible black pixels and5756weakalpha pixels; current actualGPUplanter baseline showedflatcorollas. Render preview inspected after changes (first shading too grey, adjustedshade .85+.30light). Validation/WhiteFlowerVolume Baseline.cs/Render.cs/Inspect.cs/Validate.cs,Before shader backups,baseline.png/after.png. ShaderUtil zero messages,compileup_to_date zero errors/warnings; GPUdiff147426pixels/29588lightpixels,2darkdifferencesallowedatcutoutedge. Exactuserreportedblackpixelcase not supplied inthisturn, so removed weakfringe/nativebacking rather than claiming exactreproduction. Initial Inspect JSON serialization failed onVector2.normalizedrecursion; fixed stringcoords, no runtimeerror. Initial pixeltest overstrict rejected2edgepixels; clarifiedcutout tolerance. Console no newentries; semPlay/build/saves. User exitedPlay before preview. Graphifyquery unavailableuvtrampoline.


## 2026-12-07 — Fountain children orbit tightened by two tiles

SpawnFountainTownspeople loopRadius8->6, center(64,72), .8rad following gap and .28rad/s preserved. NPCController ConfigureCircularPatrol previously rejected any requested radius below6.5; minimumRadius now min(6.5,requested), retaining collision checks and existing fallback behavior for larger routes. Both styles; no sprites/saves changed.

CompilePASS zero errors/warnings. Validation/FountainCircle/Circle.cs18000ticks30/60/240fpsPASS: radiuserror.00001001, ground maintained, patrol active, separation.79533rad (~.8, bounded collision timestep). Uses representative fountain footprintRect60,68,8,8; full authored town orbit not visually played. Console no new errors. BackupsBefore;noPlay/build/saves. Graphifyquery failed uvtrampoline; no class refactor.


## 2026-12-07 — Mild smoothing of tower enemy tile steps

CreaturePresentationPosition now passes ordinary moves through SmoothMonsterStepProgress:65%linear+35%cubicSmoothStep. Slightly reduced start/end speed (.65 normalized, previously1), center1.175, same duration/endpoints/midpoint. No actorlogic/scheduling/death/AIchanges; Koh/familiarpositions unchanged. Picket theftdash andtwolegcornerescape retain exact original interpolation. Allocationfree arithmetic only. Movement.cs helper/EnemyTheft.cs call, both graphics modes.

CompilePASS zero errors/warnings; Validation/MonsterWalkSmoothing/Validate.cs2011checksPASS (1001samplesmonotonicdiagonal/support/endpoints/midpoint/clamp, theftdash/twolegspecials); PartyWalking5cases424checksPASS including distantfastforward/nearmovementphase. Console no newerrors. No livegame visualcomparison/Play/build/saves or framebenchmark; mild subjective feel still to assess in gameplay. BackupsBefore; CODE_INDEXregenerated. Graphifyqueryfailed uvtrampoline; targeted helper, no classrefactor.


## 2026-12-07 — Sono do Pulunpa restaurado (Codex)
A folha HD tinha sleep mapeado a idle0/2 por direcao; a folha chamada sleep em FullSheet-v1 repetia essas poses. Fonte extraida ../extracted_assets/rom_monster_sprites/21_Pulunpa.json: grupo25..29 baixa o corpo40..43/44..47/etc, grupo30..34 segura43/47/51/55/59, grupo35..39 faz retorno. Interpretacao de sono pelo desenho/encadeamento (nao foi tracado callback original inteiro). HD reutiliza as60poses existentes: sleep passa pelos4cels de queda e segura o ultimo; MonsterTurnSpriteView.Reimagined nao repete a queda para especie21. Classic streaming e10cels de fallback agora apontam ao quadro deitado do grupo30, sem modificar demais pixels. Generadores build_community_monster_atlases.py e install_pulunpa_hd.py preservam correcao. Sem novos atlasHD/blobs/masks/recolor/downloads.
Validation/PulunpaSleep Before,PackClassic.cs,Validate.cs/result.txt:48checks Editor parado PASS, selecaoHD8direcoes/5tempos/hold/wake, pixelparityClassic fora10cels; offline demaisacoes/manifests preservados/PythonASTPASS. Compile0erros0avisos; Console ultimasentradas semnovoserros. SemPlay/build/saves; sensacao visual na partida nao observada. Graphify query falhou uvtrampoline.


## 2026-12-07 — Prefabs mobile editaveis cidade/torre (Codex)
Criados Resources/UI/Mobile/CityControls.prefab e TowerControls.prefab, Canvas1280x720 safearea com OnScreenStick/15OnScreenButton oficiais, referencias serializadas Overlay. City desativa lift/face; torre todasacoes. Movement agrupa base/handle para editar posicao junto. Build reutiliza layout existente e preserva custompos/size/color/text; labels padrao traduzidas na inicializacao, Menu Navigation Offset configuravel restaura offsets. TowerGameController.MobileInput carrega via AssetMode e troca em mudanca Area.Town/Tower(cidade inclui interiores), soltando controles antesdeShutdown; hostcontainerlimpo. Sem cena modificada.
Compile0errors0warnings;71checksEditor prefabs/contexto/paridadevisual/mapeamento/cleanup, InputFixture10checks prefabreal, previewGPUtower1280inspecionado. YAMLreaderreferenciasinternas/GUIDOverlayPASS (contagempathagente incluia stick; Editorconfirma15buttons). Duasfixturesiniciais adicionavamOverlayduplicado→AddCanvasnull; corrigidasGetComponent eultimasrodadasPASS. SemPlay/build/saves/celularfisico. Documentation/MobileControls.md;Validation/MobilePrefabs. Graphify query indisponiveluvtrampoline; grafoexplorer consultouGRAPH_REPORTantigo; indice regenerado.


## 2026-12-07 — Auditoria idle46monstros/51folhas (Codex)
Griffon parado tinhaidle0estatica; tabela original default selecionagrupo5(ciscar). MesmaprovaGrineut/Zu/Garuda/Golem:5tabelasDUNGEONbytes7,6,5,6,7,8,9,8 conferidas7slotsrelocados. HDidleagorareferenciawalkexistente5, Classicselecionacolunas2..6 noidle semnovaasset; manifestscommunity e5installers+buildercorrigidos. Death/Blockrestauram3celsHDanterioresestaticados. Nyuel(com/semmontaria),Unicorn,Metal,Mandara,Killer,Tyrant semcelsHDneutrosadicionais agorarespiramate1.4%Y/1.6s; adaptacao naoportquadroaquadro,nemarteextra. NovopartialIdle.cs resetaescalaemacao/disable/release; collider/actor/movimentoinalterados. NenhumaPNG/blobalterado.
Compile0erros0avisos;55.027checks51layoutsMonster/Kewne/8direcoescomspritesdummy(paramemorianaobaixartodosatlas);50ClassicLateUpdate5atlasesreais;GriffonHD5celsGPUinspecionados;PulunpaSono48regressaoPASS. SemPlay/build/saves. Documentation/MonsterIdleAudit.md eValidation/MonsterIdle(Before,native-fidget-tables,resultados,preview). Exploracoesiniciaisdebaseoverlaynao usadascomo fonte; valoresfinaisprovidosROMtabelasconfirmadas. Graphifyfalhouuvtrampoline;CODE_INDEXregenerado. Fidelidadeintegralidle6especiesrequerarteHDextra;agorausamrespiracaoadaptada.


## 2026-12-07 — Gestos mobile camera/intensidade direcional (Codex)
MobileTouchGestures novo: pinchjuntardedos zoomin,afastarzoomout via logratio, swipeup-left/down-right45deg por12%ladoMenor;16slotsfixos,ownershipapenasBeganforaUI,2dedosprioridadepinch, suprime release/tap e naoherdaswipe ao terminarpinch. Menu/foco/hotswapreset; deltasdescartadosporframe econsumidosumavez nosgatesCameraoriginais. CSSAzureDreamsPWAcanvas touch-action:none.
Overlay expoe run.75/walk.6 magnitudeRAW doStick/histerese;RunRequested integraTown/Tower,autorunCitynaoinverteanalog;manualrunpreservado efastpassturnLiftcontinuamanual. Serializadoslimiares egestos nos2prefabs,preservadascustomizacoesusuario(City7/Tower15botoes). RootUpdate leGestosantesCaptureTap;naoGetComponent/alocacaonovanosloops. NovoTGC.MobileGestures partial. UTF8antes/depoiscincoarquivoscomparadosepreservados.
Compile0errors0warnings;gestos42checks2layouts,Run21,Prefab63,menu15 eInput10regressoesPASS Editorparado;Consoleconferido. PrimeirofixtureRunusouDeltaEventbitfieldindevido,corrigidoKeyboard/GamepadState;fixtureprefab15fixosatualizadaacompararassetsatuais,naoalteradosbotoes. SemPlay/build/saves/celularfisico. Validation/MobileGestures/Before,resultados;Documentation/MobileControls.md. CODE_INDEXatualizado;Graphifyquery/updatefalhouuvtrampoline.


## 2026-12-07 — Familiares laranja no minimapa

TowerGameController.MiniMap.cs desenha familiares vivos e ativos em laranja (1,.5,.05), usando exatamente markerPulse compartilhado com itens/elevadores (ciclo de4s). Inclui colares vermelho/azul e aliados temporarios de ovos; sem exigencia de lupa ou enquadramento da camera. Koh permanece por cima, verde; inimigos vermelhos e demais regras intactos. Ambos estilos e todos tamanhos de mapa. Graphify query indisponivel (uv trampoline). Sem Play, build ou saves; verificacao por compilacao/Console, sem captura visual de partida. Backup Validation/MinimapFamiliars/Before.


## 2026-12-07 — Armadilha de fedor / Stench

Adicao solicitada: TowerTrapEffect.Stench anexado ao enum, pool comum (andares3+) e salas de armadilhas ID20; salas especiais de bombas e exclusoes GoDown preservadas. TriggerTrapFor reduz CurrentAttack/CurrentDefense em1 minimo1, preserva baselines permanentes; RestoreConditions/RestoreAttack/Defense e FinishManagedTowerRun existentes curam como usuario escolheu (atecurar/sair). Nome PT/EN e logincluidos, menuDebugautomatico. HD usa copia exata stench.png fornecido, import512/alpha;Classic reusa Poison_trap como fallback, nao arte extraida de fedor. Nenhum som nativo inventado. Documentation/StenchTrap.md. Compile0erros0avisos,fixture172checksPASS(trigger,rearm,minimo,cura,pool3..99 eexclusoes);arteClassic80x56 HD512x512/alphaPASS. SemPlay/build/saves/capturadepartida. Validation/StenchTrap Before/Validate/result eart-result. Graphifyqueryfalhouuvtrampoline.


## 2026-12-07 — Atributos mínimo1 e taxas de combate

Experience usa AttributeByte1..255 na criacao/crescimento/evolucao; ClampPermanentAttributes incluiLevel/HitBaseline e preservaHP/MP atuais,flags,XP,DodgeByte0sentinela. RestoreActor normaliza snapshots existentes semsalvar;Fusion talentos,ItemEffects sementes/curas/AttackLuckcego, townstats, ActorDefinition eforcaequipamento minimo1. Normalizacao nasfronteirasfisica/magia/projeteis/armadilhas,semUpdatepolling. Modificadoresassinadosarma/escudo preservados. MinimumCombatChanceAdjustment limita chancesfinais1%..100%; evasao suplementa apenasfalhanativaabaixode1% emalvocapaz;incapacitacaoaindaimpedeesquiva. Core.dll intocado. Documentation/AttributeMinimum.md. Compile0erros0avisos;fixture126checksPASS negativos/zero/255+,snapshots,HPMP0,modificadores,criacao,fusao,curseLuck1,gear,level99->1em5species; RNGisolado20krolls/taxa evade191crit199(~1%).RegressaoStench172/ItemStat10PASS. SemPlay/build/saves;Graphifyquery/rebuildfalharamuvtrampoline;indiceatualizado. Validation/AttributeMinimum Before,task.diff,Validate,result.json,Chance,chance-result.txt.

Console na checagem final passou a repetir NullReferenceException em MonsterTurnSpriteView.Beldo.cs:192/LateUpdate, caminho visual preexistente e nao modificado nesta tarefa (ja documentado em WarmingEggHD). Nao corresponde a erro de compilacao nem a fixture de atributos; nao controlada partida para reproduzir.


## 2026-12-07 — Botao mobile de moto depende da compra

MobileControlsOverlay cacheia controlewaitTurn noBuild e expoeSetWaitBikeVisible preservandoactiveSelfautorado,layout eoutrosbotoes;desativacao liberaOnPointerUp apenasquando controlinicializado. TowerGameController.MobileInput aplica antesdeativarCanvas e aorefresh: cidade exige home.general_store_purchases.aura_bike>0, torre preservaWait semcompramoto. Chaveconstanteconcatenadaemcompilacao,semFind/GetComponent/alocacoesnovasporframe. Prefabsnaoalterados. Compile0erros0avisos;validacaoisoladaemValidation/MobileBikeButton. SemPlay/build/saves. Graphifyqueryfalhouuvtrampoline.


## 2026-12-07 — Ícone equipado fornecido
Substituído Resources/Reimagined/Items/equipped.png pela fonte _Redesigned assets/icons/equipped.png, redimensionada de1254x1254 para128x128 com alpha e filtragem bicúbica. Meta/GUID e Classic preservados. PNG RGBA validado; backup Validation/EquippedIcon/Before. Editor/Pipeline indisponível nesta retomada; não testado no jogo. Varinha do Arquimago permanece pendente conforme checkpoint anterior.


## 2026-12-07 — Engrenagem compartilhada sem chrome
Fonte fornecida _Redesigned assets/icons/gear.png instalada em Resources/UI/Hud/gear.png128x128 RGBA,GUID preservado. CornerHud usa GUIStyle.none mantendo CrispButton/PointerButton e tooltip;icone ocupa26x26semretanguloUnity. SettingsGearVisual compartilha textura e tint douradohover/bronzepressed;mobileCacheControls aplica no OnScreenButton.settings,hidesoldText,preservaRectTransform/controlPath/raycast e layoutdos2prefabs semreescreverassets. NenhumUpdate novo/GetComponentporframe. Sprite cache unico compartilhado,semduplicacaodetextura. Indice regenerado490C#. Validacao offlinePNG128RGBA/corneralpha0/diffcheckPASS. Graphify query/update falha uvtrampoline. Editorstatus dizconectado masferramentasPipeline naoexpostas;CLI ausentedocaminho/PATH. Tentativainstaladoroficial bloqueadaporsandbox e revisaoautomatica rejeitoureexecucaoescalada porbaixar/executarscriptremoto foraescopo. Nao contornado;compilacao/Console/previewinterativo pendentes. BackupValidation/GearButtons/Before. VarinhaArquimagocontinuapendenteconformeagent6655 echeckpointanterior.


## 2026-12-07 — Ícones mobile e exceção CreateImpl
Log do usuário confirma MaterialPropertyBlock no construtor de KohSpriteView. Removida inicialização de campo em ArchmageWand.cs; bloco criado sob demanda em PresentArchmageGemTint (thread principal). Exceção inicial interrompia os demais inicializadores, explicando dictionaries null em CreateRetailBodyFrame/OnDestroy; não mascaradas essas falhas com guards. Ainda falta reproduzir no Editor.
Cinco fontes icons/{bag,confirm,cancel,bike,joystick}.png redimensionadas128x128 RGBA em Resources/UI/Hud, metadados novos. SettingsGearVisual cacheia sprites por nome e compartilha hover/pressed; CacheControls associa inventory/confirm/cancel e waitTurn apenas cidade; runtime passa towerLayout explícito. Torre preserva textoTurno. Base do stick usa joystick, handle invisível mas raycastativo; range/analógico/corrida/posições preservados. Sem alterações YAML/prefabs/saves. Offline PNG+meta/diffcheckPASS, evidênciaValidation/MobileIconSet/result.json eBefore. CODE_INDEX regenerado. Graphify query/update indisponíveluvtrampoline. UnityCLIausente/instalação rejeitada na tarefa anterior; Pipeline anuncia conexão mas não expõe comandos nesta sessão; compilação/Console/preview pendentes. Não houve tentativa de contornar rejeição.


## 2026-12-07 — Contatos dos pneus só na cidade
TowerGameController.AuraBike AllowsAuraBikeGroundContact exige Area.Town e exterior;EnsureAuraBike usa gate antes de criarveiculo. AuraBikeGroundContact cacheia controller em Initialize e consulta gate antes de criar material/textura/3siblings, SetContacts eLateUpdate. Impedecriacao na torre e oculta contatos remanescentes no frame de transicao antesdeDestroydeferred;ContactOverridegenerico restaurado. SemGetComponentporframe. Previewisoladosemcontroller continua permitido. DiffcheckPASS,indiceatualizado;compilacao/Console/visualEditorpendentes pelaindisponibilidadeCLI/Pipeline ja registrada,semnova tentativa deinstalar. BackupValidation/AuraBikeTownContacts/Before.


## 2026-12-07 — HUD/controles torre e moeda
DrawRetailTowerHud desenha engrenagem26x26 a8px da esquerda do gold130x35,alinhada centroY;reusa clique/taphoverSettings. MobileControlsOverlay oculta settingsinferior somente torre evitando duplicata;oculta4OnScreenButtons zoomIn/zoomOut/cameraLeft/cameraRight amboslayouts. MobileTouchGestures/ReadCameraControls ja consomem pinch/swipe emTown/Tower semgatearea;mantidos. Teclado/controlepreservados. Iconesfornecidos atk/rest instalados128RGBA emUI/Hud;attack usa atk,waitTurnrestTorre/bikeCidade. HudGoldText/HudLootText numericoscacheadossemG;HUDtorre usa gold_coin existente efittext,Townjausavamoeda. Naoalterados saldos/recompensas. Offline PNG/metas/diffcheckPASS;nao compilado/previewEditor pelaCLI/Pipelineindisponivel ja registrada. BackupsValidation/TowerMobileHud/Before. CODE_INDEXregenerado;Graphifyqueryfalhouuvtrampoline.


## 2026-12-07 — Engrenagem cidade no topo direito
OnGUI cidade desenha sharedsettings26x26 em(width-42,15),independentedovisualizadorouro. Mobileocultasettingsinferior tambémcidade. Plaquinhaouroquandoativa recua34px para manter8px deespacoateengrenagem. Torre mantemposicaoao ladodoouro. Clique/tap/hoverexistentespreservados. DiffcheckPASS;indiceatualizado;semcompilacao/capturaEditor pelaindisponibilidadeCLI/Pipeline ja registrada. BackupValidation/TownTopGear/Before.


## 2026-12-07 — Controles ampliados, Levantar e feedback de pressão
MobileControlsOverlay amplia confirm/cancel/inventory/lift e moto cidade para1.5×: prefabs92x62 tornam138x93. ArrangeEnlargedButtons expande bandas de linhas/colunas pela maior diferença de tamanho, preservando margens e espaços originais6px horizontal/8px vertical; aplicado uma vez noBuild, não emUpdate. Levantar cidade é ativado e ocupa antigo settings inferior(-180,122) antesda expansão;configurações permanecemHUDtopo. Lift128RGBA instalado UI/Hud/lift.png e associado ao controlelift em amboslayouts. Wait da torre permanece tamanhoanterior porque pedido era moto.
Revisão/simulação dos prefabs por unity_yaml_reader: City centroscancel(-203,67.5),confirm(-347,67.5),lift(-203,168.5),inventory(-347,168.5),bike(-491,168.5),todos138x93. Tower map(-105,67.5),cancel(-249,67.5),confirm(-105,168.5),inventory(-393,168.5),attack(-249,254),lift(-105,341.5),wait(-249,341.5),face(-393,341.5);somente controles pedidos ampliados. Zero pares sobrepostos nosdoislayouts;analógico/run/familiaràesquerda preservados.
SettingsGearVisual cria childImage semraycast para desenho e deixa rootImage transparente como alvo fixo. Pressão comprime imageminteira90% e desloca3px abaixo, alémdo tint existente;restaura noPointerUp/OnDisable/focoperda. Todosícones mobilecompartilham efeito. Joystick visual separado inclina até16graus emX/Y na direção/intensidade analógica,desloca3px,escurecelevemente e retornasuave;áreatoque eOnScreenStick não mudam. Cache de imagens/efeitos inicializadoBuild,semGetComponent/LINQ/alocaçãoheap emUpdate. Root/childgeom preserva hit testing durantepressão.
PNG/meta/diffcheckPASS;CODE_INDEXregenerado490C#. Graphifyquery/update falhouuvtrampoline. Compilação/Console/captura/interaçãoEditor pendentes,CLI/Pipelineindisponível járegistrado;semPlay/build/saves. BackupsValidation/MobileButtonScale/Before. NenhumYAMLprefab alterado.


## 2026-12-07 — Confirmar/Arremessar contextual no mobile
MobileControlsOverlay cacheia confirm/throw128RGBA em Build e alterna controlPath para attack enquanto Koh carrega item, monstro/familiar, salvage ou vaso. Usa os caminhos existentes de arremesso, volta a confirm ao soltar; menus/dialogos mantem confirm. Libera controle anterior antes de remapear, sem emitir pressao implicita na nova acao. SettingsGearVisual.SetIcon altera apenas sprite, preservando hitbox/pressao. MobileInput atualiza contexto apos MenuMode. Backup e revisao offline em Validation/MobileThrowButton; PNG/meta conferidos, indice atualizado. Compilacao/Console/teste interativo pendentes: Unity status anuncia conexao mas ferramentas nao expostas e CLI ausente; nenhum Play/build/save controlado. Pendencia anterior VarinhaArquimago permanece incompleta.


## 2026-12-07 — Botao da moto desmonta
No Update, skipAction na cidade (teclado T/remapeamento e mobile waitTurn/bike) agora encaminha para TryAuraBikeInteraction se montado; a pe continua SummonAuraBike. Reusa desmontagem existente com velocidade/momentum zerados, audio parado, apoio e estacionamento salvos. Mantem gate de salto existente e Wait da torre. Revisao estatica/diffcheck, backup Validation/AuraBikeToggle/Before. Compilacao/Console pendentes pela indisponibilidade de CLI/ferramentas Editor; sem Play/build/save acionado.


## 2026-12-07 — Chamar moto monta quando proximo
Input skipAction cidade agora tenta TryAuraBikeInteraction primeiro; a distancia horizontal <=1.5 monta pela regra existente, pilotando desmonta; longe chama por SummonAuraBike. Short-circuit impede chamar/reposicionar no mesmo clique que monta/desmonta. Teclado remapeavel e icone mobile compartilham caminho; torre inalterada. Revisao estatica e diffcheck; backup Validation/AuraBikeMountButton/Before. Compilacao/Console/teste visual pendentes por CLI/ferramentas Pipeline indisponiveis; sem Play/build/saves.


## 2026-12-07 — Clique/toque duplo pula o video atual
Novo partial VideoInput detecta dois releases em350ms/proximidade48px a720p, mouse ou touch, apenas VideoPlayer ativo em Opening/4filmesPrologo/Credits. Reset por player/url e fora de playback; ignora botoesmobile e settings. Update consome frame quando reconhece. Opening chama AdvanceOpening; Prologue flag encerra espera da coroutine mantendo cleanup e proxima cena normal (nao SkipPrologue); Credits usa SkipBeldoCredits. Sem alocacao porframe, tecladoskip preservado. Indice atualizado491C#,Graphifyqueryfalhouuvtrampoline. Revisao estatica/diffcheck,backupValidation/VideoDoubleTap/Before. Compilacao/Console e mouse/touch ao vivo pendentes: CLI ausente e ferramentasUnity naoexpostas;semPlay/build/saves.


## 2026-12-08 — Clique duplo termina subida do titulo
VideoInput inclui contexto TitlePage.Main antesTitleMenuArrivalSeconds. Mesmo detector mouse/touch350ms termina subida e chegada do menu ajustando _titleMainStarted como o atalho de confirmar existente. Reseta par ao trocar video/subida, consome frame e mobileGuiTap para nao selecionar opcao no mesmo release. Depois do menu pronto, cliques normais preservados. Revisao estatica/diffcheck;backupValidation/TitleDoubleTap/Before. Compilacao/Console/interativo pendentes pela falta CLI/toolsEditor;semPlay/build/saves.


## 2026-12-08 — Swipe horizontal vira Koh sem andar
MobileTouchGestures reconhece horizontal dominante1.2x com threshold existente12% menor lado/min24px, ignora controles e pinch; consumeFacingSwipe novo reseta porTick/foco. Controller aplica depois gates de gameplay/camera, antesmovimento: CameraRelativeMovement esquerda/direita vira no sentido da tela. Torre reusa TryTowerFace semCommitTurn; cidade muda facing/zera momentum,semtransladar. Bike preservada. Swipeverticalcamera/pinch/joystick preservados. BackupValidation/MobileFacingSwipe/Before,indice atualizado,diffcheckPASS. Compilacao/Console e testes touchisolados pendentes pela faltaCLI/toolsUnity;semPlay/build/saves.


## 2026-12-08 — Mobile Map/Rest e Follow/Wait sobreposto
Icones fornecidos map/follow/wait/rest128RGBA em UI/Hud;restGUIDpreservado. Overlay cacheia sprites, mapa novo e familiar alterna acao oferecida: Wait quando acompanhando,Follow quandoparado;pressao existente. Input familiar compartilhado teclado/mobile afeta amboscolares vivos,mesmose perdido,sem alterar AI1..6. FamiliarOrders.MovementOverride separado0AI1Follow2Wait:follow apenassegue,wait naoanda/ataca/casta;autoMix bloqueada. Novocomando manual/AI/formacao limpa override individual. CaptureFamiliarOrder grava AIoriginal (nao modoespera),sobreposicao transitoria nao gravada. Toggle limpa comandos pendentesanteriores e legacy familiarWaiting;preserva status/MP/turnos via pipeline existente. BackupValidation/MobileFamiliarToggle/Before e result.json,PNG/meta/diffrevisados,indiceatualizado. Compilacao/Console e testeinterativo pendentes:Unitystatus anuncia conexao mas tools naoexpostas/CLIausente. SemPlay/build/saves.

## 2026-12-08 — Pacotes: IDEs e Input System 1.20.2
- Rider 3.1.0->3.1.2 e Visual Studio 2.0.29->2.0.30 via `unity command package add` (commit 9a2ca8f2d, push em main). Unity CLI atualizado 1.1.0->1.3.0 (`C:\Users\tecbr\AppData\Local\Unity\bin`, já no PATH do usuário).
- Input System embutido (`Packages/com.unity.inputsystem`) substituído pelo 1.20.2 oficial do registro; manifest alinhado para 1.20.2. A cópia 1.20.1 tinha dois patches locais (asmdef `Unity.ugui`->`UnityEngine.UI`; remoção do override `InputModuleComponentFactory` em InputSystemUIInputModuleEditor.cs). A 1.20.2 foi instalada sem eles a pedido do dono, para testar se ainda são necessários; backup em Validation/InputSystemUpdate/Patched-1.20.1, pendência no HANDOFF. Recompile sem erros; Console sem erros novos (NREs de MonsterTurnSpriteView.Beldo.cs:192 são de sessão de Play anterior). Timeline embutida 1.8.13 mantida (Editor traz 6.6.0, mudança grande).


## 2026-12-08 — Inventario mobile: Confirmar/Cancelar no atalho e nome abre status
Inventory oculta apenas no mobile o atalho Familiars/ItemsF e dica de teclado, usa espaco shortcuts56h para confirmar/cancelar44pxGUI comgap8. Reposiciona OnScreenButtons existentes em Overlay via GUI.matrix->screen->parentlocal, semduplicar eventos/icons/controles; restaura layout original ao fechar inventario ou mudar para outra janela. Retem pressao/raycast. Familiar strip e familiarrows no mobile abrem status por _familiarStatus/offset;Confirm continuaacoes,Cancelar retornaItens antesdefechar. Desktop preservado. MobileInput/Overlay/Inventory;backupValidation/MobileInventoryLayout/Before. Indice atualizado,revisaoestatica/diffcheck. Compilacao/Console/previewmobile pendentes CLI/toolsEditorindisponiveis;naoexecutouPlay/build/saves.


## 2026-12-08 — Troca de posicoes mobile
Overlay.Build troca layouts confirm/inventory e cancel/lift aposArrangeEnlargedButtons,antescapturar layoutoriginal de retorno do inventario. AmbosCity/Tower; anchors/pivot/position/size trocados empares preservam espacos/tamanhos e mantem controles/pais/eventos/visibilidade. Inventario aberto continua confirmcancel no painel como pedidoanterior;ao fechar restaura novasposicoes. BackupValidation/MobileButtonSwap/Before. Revisaoestatica/diff;semcompilacao/Console/visualEditor por CLI/toolsindisponiveis. SemPlay/build/saves.
- Resultado: patches desnecessários. Dono testou sem problemas; teste no Editor (EventSystem temporário) confirmou que o InputModuleComponentFactory gera InputSystemUIInputModule com actions atribuídas. Pendência encerrada.
- Timeline: cópia embutida 1.8.13 removida (não era usada: nenhum script, .playable ou PlayableDirector) e trocada pela 6.6.0 BuiltIn do Editor via `package add`. Recompile sem erros, Console 0 erros/0 avisos.

## 2026-12-08 — Joystick mobile 2×
- `MobileControlsOverlay.EnlargeMovementArea` (chamado no `CacheControls`, uma vez no Build): dobra o grupo "Movement" dos prefabs (localScale ×2 = área de toque, arte do joystick e curso do analógico; valor normalizado do stick não muda) mantendo o canto inferior esquerdo na margem autoral (40,30) → área 360×360. Botões ancorados à esquerda que ficariam cobertos (torre: Correr e Seguir/Parar) são deslocados para a direita do pad, ordem/espaçamento preservados (run x412, familiar x522). Layout fallback sem grupo dobra base/handle/movementRange. Prefabs não alterados. Validado no Editor instanciando os dois prefabs e chamando Build: escala 2, sem sobreposição; compile e Console 0 erros. Não testado em aparelho.


## 2026-12-08 — Sliders mobile com arraste touch
Evidencia: HudFormSlider/DrawHudScrollbar apenas tratavam MouseDown/Drag/Up; CaptureMobileGuiTap apenasrelease, portanto naooferecia arraste. TryMobileSliderPointer emMobileInput captura touchId/controlID noBegan e acompanha mesmo dedo fora da faixa duranteRepaint. Convertepixels viaGUI.matrix.inverse,ignoraOSB/disabled/foco,limpa captura release/ausenciaformulario,consome tap para naoativar vizinhos. HudForm horizontal sliders(volumes/graficos) e scrollbars usamvalor touch,mouse/teclado preservados. Semalocacaono loop. BackupValidation/MobileSliders/Before,indiceatualizado,diffPASS. Compilacao/Console/teste touch real pendentes:Unitytoolsnaoexpostas/CLIausente;semPlaybuildsaves. Naoafirma reproducaointerativanofisico.


## 2026-12-08 — Unidades atrás dos tiles na Reversal; cache de paletas liberado
- **Reversal:** `ActorSpriteDepth.shader` (os dois passes) monta o plano vertical de profundidade com a inclinação `V[2].y / V[1].y`, mas dividia por `abs(V[1].y)`. Com a câmera girada 180° o "up" da câmera aponta para baixo, `V[1].y` fica negativo, o plano inclinava ao contrário e os sprites iam para trás dos tiles. Agora o sinal é mantido (com o mesmo piso de 0,25). Sem roll o resultado é idêntico. Backup em Validation/ReversalDepth/Before. Não validado no Editor (estava em Play).
- **Memória:** `MonsterPalettes` guardava para sempre cada atlas recolorido (RGBA32 2560x640 = 6,5 MB por espécie e paleta), inclusive no Redesigned, onde o atlas Classic é recolorido como fallback. Agora `Retain`/`Release` por view (`MonsterTurnSpriteView` em `BuildFrames`/`ClearFrames` e nos quadros Community; `KewneSpriteView` nos três atlas); o último `Release` destrói a textura e remove a entrada. `TrimUnreferenced()` destrói atlas criados e nunca exibidos, chamado em `TrimAssetMemory`. Sprites do caminho genérico `Apply` continuam retidos pela sessão. Backup em Validation/PaletteCacheMemory/Before. Não compilado (Editor em Play).

## 2026-12-08 — Folhas indexadas restauradas, paleta no shader e outras economias de memória
- **Regressão encontrada e corrigida (anterior a esta tarefa):** a compressão TinyPNG do commit 01fadecd (3/12) reduziu as folhas indexadas Classic dos monstros (vermelho = índice da paleta, quase pretas) a 1–2 índices: monstros Classic viravam silhuetas de uma cor. Afetadas: 39 `Resources/Monsters/RetailActions`, 6 `Resources/Monsters/Community`, 327 `StreamingAssets/Monsters/Community` e `Town/Racetrack/NyuelIndexed.png`.
  - RetailActions: regeneradas do `DUNGEON.BIN` com `Tools/build_retail_monster_actions.py` (`bake(..., cell=128)`); a máscara alfa das 39 bate pixel a pixel com a versão danificada.
  - StreamingAssets: reconstruídas a partir do manifesto existente (hash de cada quadro-fonte em `source_sha256`), o que preserva as edições manuais (idle = caminhada de Griffon/Grineut/Zu/Garuda/Golem, sono do Pulunpa). As 327 batem em alfa; o manifesto não mudou. Fallbacks em Resources/Community e os idle não referenciados: célula a célula pela mesma máscara.
  - Nyuel da corrida: `Tools/build_racetrack_nyuel.ps1`.
  - O gerador `build_community_monster_atlases.py` agora acha `fullmonsters.json` e `UBoatIndexedActions.png` em Old Files (arquivados em 3/12). Backups em Validation/IndexedAtlasRestore/Before.
  - **Novo `Tools/check_indexed_atlases.py`:** falha se uma folha indexada tiver menos de 3 índices. Rodar depois de qualquer otimização de PNG; não passar essas pastas pelo TinyPNG.
- **Paleta no shader (folha usada uma vez):** `ActorSpriteDepth.shader` e `FusionGlow.shader` (fade aditivo da morte) leem a folha indexada original e buscam a cor numa tabela 64×4 por espécie (`AzureMonsterPalette.hlsl`; propriedades `_MonsterIndexed`, `_MonsterPaletteRow`, `_MonsterPaletteLut`). Antes, cada espécie e gênero criava uma cópia RGBA32 recolorida de 6,5 MB.
  - `MonsterTurnSpriteView.Palette.cs` usa esse caminho quando o ator tem `ActorSpriteDepth`; sem ele, cai na recoloração CPU antiga. Com quadros HD ativos, a busca é desligada. O after-image da esquiva copia o bloco de propriedades.
  - `MonsterPalettes.PaletteLut` (cor faltante cai na inimiga; alfa 0 mantém o texel cru, como antes) e `ReadPixels` (cópia pela GPU para texturas sem Read/Write).
  - As 45 folhas de Resources e as 17 `Sprites/Monsters/Community/*IndexedActions` agora são importadas sem Read/Write (`CommunityAssetImporter`); as animações baixadas de StreamingAssets descartam a cópia CPU.
  - `BuildFrames` também reconstrói quando `GroundedIdle` muda (com a paleta no shader a textura não muda, e o pivô no chão seria ignorado). Efeito colateral: o pivô no chão agora também vale para monstros com a paleta inimiga, o que antes não acontecia.
  - Cache de recoloração CPU com contagem de referências (`Retain`/`Release`/`TrimUnreferenced`, chamado em `TrimAssetMemory`).
- **Folhas não exibidas carregadas pela cena:** 16 prefabs de monstros indexados (Baloon, Barong, Garuda, Glacier, Golem, Killer, Kraken, Mandara, Maximum, Naplass, Picket, Stealth, Tyrant, Viper, Weadog, Zu) referenciavam `*IndexedActions.png`, mas o `Awake` sempre carrega a RetailActions por caminho. Como a cena principal referencia os prefabs, as 16 folhas ficavam na memória o jogo todo. O campo `_atlas` foi zerado nesses prefabs (backups em Validation/PaletteCacheMemory/Before/Prefabs). Estimativa pelas dimensões: ~3,7 MB de GPU + 3,7 MB de CPU cada.
- **Elevador:** a cena serializa a folha HD de 1254×1254 (`_elevatorSheet`), residente desde o título. `ReleaseSerializedElevatorSheet` (no `Start`) a descarrega; `EnsureElevatorSprites` a recarrega por caminho quando necessário (a torre prefere a cópia de StreamingAssets).
- **Validação (Editor fora do Play, objetos isolados, scripts em Validation/PaletteShader):** `Lut.cs` (279 milhões de pixels, 45 folhas × 4 gêneros, 0 diferenças contra a recoloração CPU), `Gpu.cs`/`GpuSharp.cs` (shader real, 32 pares, diferença máxima 0, com e sem sharp bilinear; leitura pela GPU = PNG do disco), `View.cs` (componente real: caminho GPU, fallback CPU, gêneros, HD, liberação), `Prefabs.cs` (16/16), `Kewne.cs`. Compilação sem erros; Console sem erros. Não testado em partida nem em build WebGL.
- **Pendente (não relacionado):** `NullReferenceException` recorrente em `MonsterTurnSpriteView.Beldo.cs:192` (`_beldoClips[clip][direction]`) durante a luta do Beldo.

## 2026-12-08 — Auditoria das folhas de ação dos monstros; mais memória
- **Auditoria** (`Validation/MonsterActionAudit/audit.py` + `result.txt`): confere, para os 51 layouts HD, que as 7 ações existem em 8 direções com quadros válidos e se ataque/magia/sono/hit não repetem só poses de idle; e, para os atlas Classic (RetailActions/Community), se as colunas de ataque/magia/sono são cópias do idle. Os casos marcados foram conferidos nas tabelas da ROM (`extracted_assets/rom_monster_sprites`).
- **Corrigido — sono Classic do U-Boat:** a cadeia de sono (grupo 70) começa e termina em poses de idle e o `bake` amostrava as pontas, então o U-Boat "dormia" de olho aberto. `build_retail_monster_actions.py` agora mantém só as poses exclusivas do sono quando existem (afeta só o U-Boat). `monster_18.png` regerado: só as colunas 18–19 mudaram; `check_indexed_atlases.py` OK. Antes/depois em `Validation/MonsterActionAudit/UBoatClassicSleep`.
- **Fiéis à ROM (não são erro):** Baloon e Mandara têm o grupo de sono igual ao idle no original; Glacier/Zu/Volcano/Grineut têm ataque/magia feitos de partes compartilhadas omitidas na extração, e o Classic cai no idle (o HD tem poses próprias). Cyclone HD tem 8 vistas pintadas (sem espelho), Manoeva usa o mesmo corpo para ataque e magia, Frog não tem ataque — todos intencionais.
- **Pendentes de decisão (não alterados):** Noise HD: o sono usa a pose agachada (nativa 35) e o "hit" usa as poses de olhos fechados tocando flauta (nativas 40–41); pelos grupos da ROM (25/30/35 = baixar/segurar/levantar, como no Pulunpa) a flauta de olhos fechados parece ser o sono. Pulunpa HD: ataque = poses de idle (grupo nativo 10, `[0,2]`, plausível com o avanço do runtime) e magia = grupo 15. Flame (HD e Classic) não tem sono no banco nativo e segura o idle.
- **Memória:** prefabs Pulunpa/Troll/Flame não referenciam mais `PulunpaActions`/`TrollActions`/`FlameActions` (o `Awake` sempre troca pelo atlas Community/Troll equipado; ~2,5 MB cada com Read/Write, residentes pela cena). Folhas RGB `CycloneActions`, `NoiseActions`, `kewne-actions`, `kewne-locomotion`, `GhoshActions` e `Tower/Troll*Actions` sem Read/Write: `MonsterPalettes.Recolor` agora lê folhas RGB pela GPU também (o `Apply` genérico continua só com texturas legíveis) e o pivô `GroundedIdle` usa `ReadPixels` sem exigir Read/Write. Recoloração idêntica (hash por variante, `Validation/RgbSheetReadback`), pivô idêntico ao PNG (3/3), regressões View/Kewne/Prefabs ok, Console sem erros. Não testado em partida nem em WebGL; CPU não foi medida em profiler.

## 2026-12-08 — Flame apaga o fogo dormindo; sono/hit do Noise HD invertidos
- **Flame (Redesigned):** `MonsterTurnSpriteView.FlameFire.cs` envia `_FlameMotion.w` (0 aceso → 1 dormindo); vai a 1 em 1,6 s ao dormir e volta em 0,35 s ao acordar. `FlameFireHD.shader`: chamas do elmo, viseira e botas encolhem para 24%, queimam mais devagar e mais vermelhas, sem faíscas, com brasas tremeluzindo. Adição do remake. O Classic não tem esse efeito de fogo separado e não mudou.
- **Noise (Redesigned):** `Noise.json` agora usa as poses de olhos fechados tocando flauta (grupos nativos 25/30/35, mesma estrutura do sono do Pulunpa) como **sono**, e a pose agachada (antes rotulada sono) como **hit** e **defeated**. O sono não repete: baixa e segura a pose (`loop` desligado para as espécies 21 e 23). `install_noise_hd.py` aplica a mesma troca se for rodado de novo. A folha Classic autoral (`NoiseActions.png`, sono deitado) não mudou.
- Validação no Editor, sem Play: `Validation/NoiseSleepSwap/Validate.cs` (45 checagens: sono nas 8 direções, hit, acordar; fogo do Flame apagando e reacendendo) e `Validation/FlameSleepFire/Render.cs` (GPU, prévia `extinguish-preview.png`). Backups em `Before/` de cada pasta.

## 2026-12-08 — Volta da torre: tela preta até Koh estar na cama
- **Causa:** `ReturnToTown` monta a cidade com Koh no portão (`EnterTown`) e começa `LoadInterior` da casa, que zerava `_fadeToBlack` antes do carregamento assíncrono. Enquanto a casa carregava, a cidade aparecia com Koh fora do portão (mais visível quando a carga demora, como no WebGL). Além disso, `LoadInterior` abortava se houvesse vaso/item carregado ou outra transição em andamento, deixando Koh de vez no portão.
- **Agora** (`TowerGameController.Interiors.cs`, `WakeUp.cs`): na volta da torre (desmaio e magia de retorno) a tela fica preta (`_fadeToBlack = 1`) durante toda a carga; item/vaso carregado não bloqueia a ida para casa; espera até 3 s por uma transição em andamento. `PlayWakeUp` abre a tela (`FadeInAfterTowerReturn`, 0,6 s, um quadro depois) já com Koh deitado na cama e a câmera posicionada. Se a cena da casa faltar ou não houver célula para acordar, a tela abre mesmo assim (0,5 s). Portas comuns não mudaram; a volta do Beldo (rota própria) também não.
- Validação no Editor, sem Play: `Validation/DefeatReturnFade/Validate.cs` (5 checagens: item carregado não bloqueia, tela preta forçada, sala ausente reabre a tela, transição de porta inalterada, abertura monótona de 1 a 0). A volta completa da torre não foi jogada.

## 2026-12-08 — Weedy HD com a cabeça na proporção original
- Medição em escala de mundo (`Validation/WeedySize/Measure.cs`, prefab real `NPC_Weedy` nos dois estilos): a Weedy HD já tinha a altura da Classic (célula 2,35 vs 2,40 unidades), mas a cabeça era ~20% mais larga (20,5 vs 17 px nativos), o que a fazia parecer maior.
- Escolha do dono: corrigir a proporção da cabeça. Sem gerador de imagem nesta sessão, `Tools/scale_weedy_hd_head.py` corta cada uma das 45 poses no pescoço (linha mais estreita na faixa central), reduz só a parte de cima (cabelo, rosto, coque) por 17/20,5 ancorada no centro do pescoço e recompõe o corpo intacto por cima. Pés, pivôs, clipes, tempos e o JSON não mudaram. Cabeça agora 17,4 px nativos (Classic 17).
- Fonte atualizada em `Validation/HdMove/Originals/Town/Residents/Retail/wedy.png` (+ `.meta` copiado do `paty`, mesmas configurações) e blob `StreamingAssets/HdArt/Town/Residents/Retail/wedy.dxt5z` reconstruído com o encoder compartilhado (de baixo para cima). Backup do PNG/blob anterior em `Validation/WeedySize/HeadScale/Before`; não rodar o script de novo sobre a fonte já reduzida.
- Validação: blob decodificado igual ao PNG (erro médio de alfa 0,15; invertido daria 15), prévias `before-after.png` e `classic-before-after-world.png` revisadas. Classic intacto. Não visto em partida.

## 2026-12-08 — Passarinhos do gato sem asas no chão
- `TownCatAndBirds.CreateFrames`: os passarinhos do chão (pulando, ciscando, decolando/pousando) usavam pivô 0,08 acima da base do quadro, então pés e pontas das asas abaixadas ficavam abaixo da raiz, que já está na altura do terreno. Pivô agora (0,5; 0), como o do gato. Arte, recortes, escala e voo inalterados; os pássaros pousados nas árvores (`TownTreeBirds`, pivô 0,1 no galho) não mudaram.
- Compilou sem erros. `Validation/BirdGrounding/Validate.cs` (gato + pássaros, 3 inclinações de câmera, espelhado) preparado, mas não rodado: o Editor estava em Play. Backup em `Validation/BirdGrounding/TownCatAndBirds.before.cs`.

## 2026-12-08 — Cerca inteira da carpintaria em madeira; nomes no debug de armadilhas
- `CarpenterFenceUv`: o retângulo que escolhe as faces da cerca (materiais page_8_clut_29769/29771/29772) ia de z 65,9 a 69,8 e até y 1,26, deixando de fora a fileira da frente (z ≈ 63,5) e as tampas dos postes (y ≈ 1,3), que continuavam com os rebites metálicos no Redesigned. Agora x 78,9–89,1, z 62,9–69,9, y até 1,45: 400 vértices remapeados (antes 208). A outra cerca com os mesmos materiais (x 93–103, z ≈ 81) não muda. Classic intacto. `Validation/CarpenterGate/FullFence` (fixture com o OBJ real, GPU antes/depois, análise das faces em `fence.py`).
- Debug: a Varinha do Arquimago (Num 0, catálogo `inventory_text.json` kind 16 id 11) e a armadilha Fedor (Num 2, enum `TowerTrapEffect`) já estavam nas listas (`Validation/DebugPickers.cs`). A lista de armadilhas agora mostra os nomes traduzidos (`TrapDisplayName`), então aparece "Fedor" em vez de "Stench".
- Passarinhos: `Validation/BirdGrounding/Validate.cs` rodado, 156 casos passaram.

## 2026-12-08 — Pés de Tyrant/Maximum/Dragon HD; andar 40 (ovo, elevador, Kewne absorvido)
- **Chão:** nos atlas HD de Tyrant, Maximum e Dragon parte das patas ficava abaixo do pivô (até 0,09 unidade) e sumia sob o piso. `Tools/ground_monster_hd_pivots.py` sobe o pivô de cada quadro até a linha opaca mais baixa (alfa ≥ 128) só quando a arte passa dele (76/64/96 quadros); arte e layout do JSON intactos. Backups em `Validation/MonsterHdGrounding/Before`. Outros monstros têm até ~0,1 (Flame, Noise, Griffon, Pulunpa 0,31 em poses de ataque/queda); não alterados sem pedido.
- **Último ovo (andar 40):** o ovo do selo (`CreateBeldoSeal`) era criado sem `BindGroundItemIcon`, então ficava com o ícone clássico; agora usa o mesmo vínculo dos ovos do chão.
- **Elevador do andar 40:** a arte decorativa adicionada nesta data foi retirada a pedido do dono; o andar 40 volta a não ter elevador (`CreateTowerElevator` só com `CanAscendFromFloor`). No layout 1 a célula de saída (32,26) é piso comum (kind 47, igual às vizinhas), sem tile próprio de elevador.
- **Kewne absorvido (`TowerGameController.BeldoKewneApproach.cs`):** do roteiro original (DUNGEON.BIN, script em 0x135CDC0) e do decomp (`create_scripted_encounter_object` 0x80173140, `advance_linked_actor_motion_script` 0x80171D74, `advance_beldo_large_mode` 0x8016F3C4): antes da primeira fala um Kewne roteirizado nasce 1 casa à esquerda e 7 atrás do Koh, espera 31 quadros, voa 7 casas em 56, pausa 31, olha para o Koh e volta (30); a primeira fala só começa aí; durante ela voa mais 2 casas em 16. Depois de "...a part of me!" dá um impulso de 1/4 de casa em 8 quadros, os efeitos de absorção aparecem no Beldo no quadro 3 e ele some no 8, logo antes da pose de fusão. **O Kewne não tem fala de texto nessa parte do roteiro original** (só Beldo e Koh "[?????]"). Aproximações: pose do impulso = pose de ataque; efeito no Beldo = `_fxMagic`. O Kewne do grupo fica oculto durante a cena e volta ao fim dela (não muda a luta).
- **Beldo:** a luta usa o banco retail (`Tower/Retail/Beldo/Boss`) nos dois modos; não existe arte HD das formas com o braço do Kewne e a espada.
- Compilou sem erros; não testado em Play.

## 2026-12-08 — Kewne absorvido fica indisponível na luta; Seraphim cravada em HD
- Quando o Kewne roteirizado some dentro do Beldo (`AbsorbPartyKewne`, em `BeldoKewneAbsorbed`), o Kewne do grupo que estiver invocado (colar vermelho ou azul, ou carregado) vai para a bolsa sem animação, e até o fim da luta (`StartBeldoEnding`, vitória ou resgate; também zera em `ResetBeldoEncounter`) os comandos Invocar, Guardar e Mandar para casa recusam com "Kewne agora faz parte do Beldo e não responde." (`ExecuteFamiliarCommand`). Pedido do dono; no original o Kewne está fundido ao braço do Beldo durante a luta.
- **Seraphim cravada no chão (andar 40, Redesigned):** `Tools/build_planted_seraphim_hd.py` gira a pose horizontal da Seraphim HD (`KohWeaponsHD/Sword11`, célula 2) para ponta para baixo e grava `Resources/Reimagined/Tower/Retail/Beldo/SwordPlanted.png`; `PlantedSeraphimSprite` usa essa arte com a mesma altura e o mesmo pivô enterrado da pose retail 647 (o brilho piscando usa a mesma). Classic mantém o sprite retail. Escolhida ao montar o andar. `Validation/SeraphimPlanted/Validate.cs` passou (altura e base iguais).
- Compilou sem erros; não testado em Play.

## 2026-12-08 — Pular o diálogo do Beldo no 40F; retrato do Koh no final
- **Pular:** nas cenas do andar 40 (introdução, resgate, vitória), segurar Cancelar por 2 s (mesmo tempo e ícone do pular do Kewne/prólogo, `DrawDialogueSkipPrompt`) liga o avanço rápido (`_beldoSkipping`, `HandleBeldoSkip` em `TowerGameController.Beldo.cs`): páginas e pausas (`BeldoButton`, `BeldoWait`, agora de instância) passam na hora, vozes não tocam, imagens do flashback trocam sem animação e o voo do Kewne termina na hora. Todos os efeitos do roteiro continuam acontecendo (fusão, espada, flags, música, recompensa). A escolha de perdoar o Kewne sempre para o avanço e espera o jogador. A visão do 31F não tem pular. `Validation/BeldoSkip/Validate.cs` passou (6 checagens).
- **Retrato do Koh:** nas falas do Koh no fim do jogo (resgate/vitória no 40F e reencontro em casa) aparece o retrato Reimagined `Dialogue/Koh_variant0_frame0` (só existe no Redesigned; no Classic segue sem retrato). A fala "[?????]" da introdução não mudou.
- Compilou sem erros; não testado em Play.

## 2026-12-08 — Animação de subir de nível igual ao original
- **Fonte:** `begin_selected_target_level_up` (decomp `src/dungeon/player/begin_selected_target_level_up.c`): ação 9, o Koh mantém a direção, a tabela de quadros vira `return_magic_frames` (0x800DD0F8, a mesma sequência direcional de acordar do sono, `update_player_sleep_action`), toca o som 0x201 e o timer da ação é 0x78 = 120 quadros. Também chama `select_nearby_target_and_initialize_slot(..., 8, 0x300)`, que aproxima a câmera (profundidade 0x300); esse zoom não foi portado.
- **Antes:** o remake girava o Koh pelas direções e fazia 3 pulinhos com poses de andar por 2,4 s (invenção).
- **Agora** (`KohSpriteView.cs`, `KohSpriteView.ReturnPose.cs`, `TowerGameController.Experience.cs`): direção travada no início; os 6 cels do banco `KohReturnPose` (HD `KohActionsHD/return` no Redesigned) com 2, 4, 12, 2, 2, 2 quadros a 30 Hz, depois segura o cel em pé; duração 120/30 = 4 s (antes 2,4 s). Arma/escudo e contato das botas escondidos durante a ação (o banco tem poses curvadas/deitadas). A fanfarra continua a música LevelUp do remake.
- `Validation/LevelUpPose/Validate.cs` passou (8 direções × 120 quadros × 2 estilos); regressão `Validation/WindCrystalPose` passou. (`Validation/KohReturnPose/Validate.cs` já estava desatualizado desde a mudança do Cristal de Vento para o cel em pé.) Compilou sem erros; não testado em Play.
- **Correção (mesmo dia, dono: "Koh está caindo de cara, o correto seria um pequeno salto"):** os primeiros cels do banco `return_magic_frames` são o Koh deitado de bruços (sequência de acordar), e o original inicia a sequência no índice 1, não 0 (`set_sprite_animation_frame(..., 1, 1)` contra `0` ao acordar); a ordem exata a partir daí não foi decodificada. Agora o salto usa só os cels no ar (4 decolagem, 3 ápice, 4 pouso; 16 quadros, arco de 0,28 unidade) e fica no cel em pé 5 até o fim dos 4 s. Interpretação a partir da descrição do dono. `Validation/LevelUpPose/Validate.cs` atualizado, mas não rodado: o Editor entrou em Play.
- **Ajuste (mesmo dia):** controle volta mais cedo: `LevelUpCelebrationDuration` 4 s → 1 s (pulo de 16 quadros + um instante em pé; pedido do dono, o original segura 120 quadros). Chão: os cels do banco `KohReturnPose` (inclusive o cel em pé, 2 px) passavam do pivô fixo 11 e afundavam no piso; agora cada cel tem o pivô na linha opaca mais baixa (alfa ≥ 32, −0,25, nunca acima de 11), lido uma vez pela GPU (`MonsterPalettes.ReadPixels`), e o HD `return` copia o pivô normalizado do cel nativo (mesmo esquema de `warming`/`sleep`). Vale também para a pose em pé do Cristal de Vento. Compilou; não testado (Editor em Play).
- **Ajuste 2 (mesmo dia, dono: "ele está fazendo a primeira parte da animação de cair"):** os cels 3 e 4 se inclinam para frente como começo de queda. O subir de nível agora fica no cel em pé 5 o tempo todo e só o corpo sobe e desce (arco de 16 quadros, 0,28 unidade), com o pivô corrigido no chão. `Validation/LevelUpPose/Validate.cs` passou (1920 checagens) e `Validation/WindCrystalPose` passou.
- **Ajuste 2 (mesmo dia, dono: "ele está fazendo a primeira parte da animação de cair"):** os cels 3 e 4 se inclinam para frente como começo de queda. O subir de nível agora fica no cel em pé 5 o tempo todo e só o corpo sobe e desce (arco de 16 quadros, 0,28 unidade), com o pivô corrigido no chão. `Validation/LevelUpPose/Validate.cs` passou (1920 checagens) e `Validation/WindCrystalPose` passou.

## 2026-12-08 — Kewne entra na torre já invocado
- Pedido do dono: se o Kewne estiver no inventário ao entrar na torre, ele entra andando ao lado do Koh (como o Kewne inicial do tutorial), sem a animação de sair da bolsa. `TowerEntryKewneWalks` (`TowerGameController.ArrivalWalk.cs`) agora vale para qualquer Kewne saudável que seja o familiar de entrada; antes só para o Kewne recém-encontrado no portão. `PreferKewneForTowerEntry` (chamado em `EnterTower`): se o Kewne estiver na bolsa como reserva e outro familiar for o ativo, o Kewne vira o ativo e o outro vai para a bolsa (fica disponível normalmente). Kewne derrotado ou outras espécies seguem o caminho antigo (saem da bolsa depois do portão).
- `Validation/TowerArrival/Validate.cs` atualizado para a regra nova e passou; `Sequence.cs` passou (3 casos). Compilou sem erros; não testado em Play.
- **Ajuste 3 (mesmo dia, dono: "um pulinho levantando o joelho direito e o braço esquerdo, depois cair"):** essa pose é o cel 4 do banco `return_magic_frames` (no ar, joelho erguido, braços abertos; conferido renderizando os 216 grupos do banco do Koh, `Validation/LevelUpPose/Bank`, prévia `return-cels-3-5.png`). O cel 3 é que se inclina como queda. Agora: 2 quadros em pé, o pulo de 16 quadros no cel 4 (arco de 0,28) e pouso no cel 5. `Validation/LevelUpPose/Validate.cs` passou (1920).

## 2026-12-08 — "LEVEL UP!!" sobre a unidade, magia do Noise com flauta, botão Seguir/Parar
- **Texto de level up (`TowerGameController.LevelUpPopup.cs`):** do decomp, `raise_entity_level` chama `create_actor_value_popup(0x8003, unidade, -2, 1)`: valor -2 = segundo texto da tabela de popups ("LEVEL UP!!", ao lado de "MISS!!" no DUNGEON.BIN 0xA3BB0), espera 0x18 quadros, flag 0x8000 = piscar. Movimento de `update_attached_fading_effect` (30 Hz), simulado uma vez: nasce 0x80 acima, cai com velocidade que cai pela metade a cada 2 quadros, quica com metade da força até assentar, clareia em 16 quadros, segura 8, encolhe a zero em 8 descendo 6 por quadro (44 quadros + 0,8 s de espera). Brilho: claro a cada 4º quadro, escuro nos outros (0xF0F0F0/0x404040). Acompanha a unidade. Vale para qualquer unidade que sobe de nível na torre (Koh, familiares, inimigos), chamada em `SetActorLevel`. Escala no mundo (0x80 = meia casa) e o tom dourado são do remake. Desenhado junto dos números de dano. `Validation/LevelUpPopup/Simulate.cs`.
- **Noise:** a magia/habilidade toca a flauta. HD (`Noise.json`, `install_noise_hd.py`): `magic` alterna as duas poses da flauta na boca de cada direção (as mesmas do sono, 6 ticks cada). Classic (folha autoral `NoiseActions`): `CastColumn` usa as colunas 9/10 (flauta na boca) em vez das 12/13. Backups em `Validation/NoiseFluteCast`.
- **Botão Seguir/Parar dos familiares (`ToggleFamiliarMovementOverride`):** agora alterna entre a IA atual do familiar (override 0, "seguir") e Parar (override 2). Parado ele não anda nem usa magia, mas ataca fisicamente o inimigo que encostar nele, inclusive perdido (fora se sapo ou confuso). Antes Seguir forçava só acompanhar (override 1) e Parar não atacava. Backup em `Validation/FamiliarStayToggle`.
- Compilou sem erros; `Validation/NoiseSleepSwap` passou. Não testado em Play.
- **Sapo flutuando / Noise atravessando o chão (HD):** medido em cada quadro do atlas fonte (alfa ≥ 128): o Sapo tinha até 0,14 unidade de vão entre os pés e o pivô (média 0,09); o Noise passava até 0,16 abaixo dele (poses deitadas/agachadas). `Tools/ground_monster_hd_pivots.py` ganhou `--snap` (também desce o pivô quando a arte flutua): Sapo com `--snap` (25 quadros, vão 0), Noise no modo normal (51 quadros erguidos, nenhum abaixo do chão). Só o JSON muda; arte intacta. Backups em `Validation/MonsterHdGrounding/Before2`. Se `install_noise_hd.py` for rodado de novo, rodar o grounding outra vez. Não testado em Play.
- **Créditos finais:** removido o botão "Pular créditos" do canto; fica só o ícone de segurar para pular no topo (e o clique/toque duplo do vídeo).
- **Volta para casa na chuva (fim do jogo), NPCs dentro da mesa:** `TryHomecomingPlace` só testava um raio de 0,2 na navegação, que não tem pernas/tampo de mesa, e os sprites (~0,9 de largura) invadiam os móveis. Novo `TownInteriorScene.LowObstacleTop` (`TownInteriorScene.Obstacles.cs`): maior triângulo capturado entre 0,2 e 1,3 de altura (tampos, pernas, armários, paredes) que encosta num disco, lido uma vez da malha. O posicionamento agora recusa pontos a menos de 0,45 (corpo) desses obstáculos, das superfícies de móveis e dos móveis comprados que ocupam o chão (`HomecomingFurnitureNear`). Mapa da casa 2 em `Validation/HomecomingPlacement/house2-map.txt` (mesa bloqueada, ~1000 pontos livres). Vale para as três casas. Não testado em Play.
- **Jorda, Selfi e Fur grandes demais (HD):** medidas na escala do mundo (`Validation/ResidentSize/Measure.cs`, prévia `classic-vs-hd.png`): mesma altura do Classic, mas cabeça/chapéu/barba bem maiores. Escolha do dono: reduzir a figura inteira. `pixelsPerUnitScale` ÷ 0,9 em `yoda.json` (4,5→5), `selfy_equipped.json` (3→3,333) e `far.json` (4,5→5): 10% menores, pés no mesmo lugar (pivô normalizado). Ficam ~10% mais baixas que no Classic. Backups em `Validation/ResidentSize/Before`. Reinstalar esses bancos (instaladores HD de Jorda/Fon, Selfi e moradores restantes) desfaz o ajuste. Não medido depois da mudança (Editor em Play).
- **Controles mobile da torre reorganizados (`MobileControlsOverlay.ApplyTowerGrid`, só na torre):** grade 3×3 no canto inferior direito, todos os botões no tamanho grande (138×93, margens 36/21, espaços 6/8). Linha de cima: mapa, ataque, pular turno (à direita do ataque); meio: itens, confirmar, cancelar (à direita do confirmar); baixo: levantar, familiar Seguir/Parar (abaixo do confirmar). Correr e Virar removidos (o analógico corre quando empurrado até o fim; o deslize horizontal vira o Koh). Prefab não alterado; aplicado no Build. `Validation/MobileTowerLayout/Validate.cs` (prefab real, sem sobreposição). Cidade inalterada. Não testado em aparelho.
- **Grade da torre, ajuste:** linha de cima ataque / familiar Seguir-Parar / pular turno; meio itens / confirmar / cancelar; baixo levantar / (vazio) / mapa (abaixo do cancelar).
- **Janela de diálogo/log no mobile não cobre os controles (`MobileControlsWindowLimits` + `MobileControlsOverlay.TryVisibleControlsBounds`):** limites dos controles visíveis em pixels de tela, convertidos para o GUI. Em menus (diálogo) só o analógico elevado aparece acima da janela: a altura máxima da janela fica abaixo dele (se sobrar pelo menos 15% da tela). No jogo, o log sobe para acima dos botões e do analógico (se o topo deles ficar abaixo de 30% da altura). Fora do mobile nada muda.
- **Inventário mobile:**
  - Bug: os botões Confirmar/Cancelar posicionados sob a lista de itens eram filhos das ações de jogo, que o modo menu esconde, então só aparecia a moldura vazia. Agora vão para a área segura enquanto o inventário está aberto e voltam para a grade ao fechar; a moldura vazia não é mais desenhada no mobile; botões no formato 138×93 do tamanho que couber. `Validation/MobileInventory2/Validate.cs` (prefab real) passou.
  - Tocar num item ou num familiar (lista e faixa de familiares) abre o submenu de ações (usar, levantar, dar...), como no PC; antes o familiar abria a ficha.
  - Deslizar para o lado no inventário troca entre o Koh e os familiares (gestos ativos com o inventário aberto; `InventoryCharacterDelta` lê o deslize).
- Compilou sem erros. Não testado em aparelho.
- **Mobile sem textos de ajuda de teclas:** `WithInteractHint`/`WithCancelHint` devolvem só o rótulo no mobile (sem "[OK]"/"[Voltar / Pular]"), e as linhas de ajuda do inventário (personagem, confirmar/voltar dos comandos do familiar e das ordens) não são desenhadas no mobile.
- **Menu de posição do familiar (`DrawFormationDiagram`, FamiliarOrders.cs):** diagrama com o Koh no centro (rosto da ficha de status), as 8 casas em volta e os familiares desenhados com os retratos da ficha (marcador da cor do colar no canto); o outro familiar aparece na casa dele. Ao mudar a seleção, o familiar gira em volta do Koh até a nova casa (720°/s, caminho mais curto). Tocar/clicar numa casa confirma. **O menu original fica num overlay de menu ainda não decodificado (a ordem só aparece no decomp como o comando 0x90 / `set_familiar_formation_offset`); o desenho segue a descrição do dono, não o gráfico extraído.** Compilou; não testado em Play.
- **Controles mobile só durante o jogo (`MobileControlsOverlay.SetVisible`, `MobileControlsWanted`):** escondidos no título, nos vídeos de abertura, no prólogo, na volta para casa/créditos e durante qualquer diálogo (`_dialogueLine`); voltam quando o diálogo termina. Esconder desliga só o Canvas (os OnScreen continuam ativos, então o dispositivo virtual não some), solta toques presos, não bloqueia toques no GUI e não limita a janela de diálogo. Aplicado já na criação, para não piscar entre os vídeos. `Validation/MobileVisibility/Validate.cs` passou. Não testado em aparelho.
- **Lojas e Configurações com a portinha:** `ShopBackButton` desenha a porta centralizada e sem o texto da tecla ao lado (`DrawDoorIcon`, reaproveitado). Fur: saiu a opção "Leave/Sair" (fica Comprar e Compras; sair pela porta). Ferreiro (Barry): saiu "Just looking around". Loja de monstros: saiu "Just looking around" e entrou a porta na lista de serviços, que leva à despedida original. Configurações: o "X" do canto, a linha "Fechar" e os "Voltar" dos gráficos e do mapeamento viraram a porta (a linha continua selecionável pelo teclado). Backups em `Validation/ShopDoors`.
- **Controles mobile não voltavam na cidade:** `_dialogueLine` guarda o último texto depois que a conversa termina, então a visibilidade e o modo menu ficavam presos. Agora usam `IsDialogueWindowActive`.
- **Vivian (HD) fora de proporção:** 9% mais baixa que o Classic (1,54 contra 1,69) e cabeça 15% mais larga. Cabeça reduzida com `Tools/scale_weedy_hd_head.py` (agora aceita `--frames/--cell/--cols/--scale`; Vivian `--frames 39 --scale 0.865`), blob refeito, e `pixelsPerUnitScale` 4,5→3,8858 para a altura igualar a do Classic (1,689). Fonte em `Validation/HdMove/Originals/.../vivian.png` (+ `.meta` copiado do `paty`); backups e comparações em `Validation/VivianHead` e `Validation/ResidentSize/vivian-classic-vs-hd.png`. Não rodar o script de novo sobre a fonte reduzida.
- Compilou sem erros; não testado em Play.
- **Proporção de Cherrl, Mia e Patty (HD):** medidas na escala do mundo (`Validation/ResidentSize/girls-classic-vs-hd.png`): alturas iguais ao Classic (Cherrl 1,93/1,95, Mia 1,65/1,61, Patty 1,84/1,84), cabeças próximas; nada alterado. Beldo ainda não conferido.
- **Proporção do Beldo (HD):** `Validation/BeldoHD/Render.cs` refeito: mesmo tamanho do Classic (altura 114 contra 115 px na prévia de 256, largura 64 nos dois). Diferença só de altura em relação ao chão: o HD tem os pés no chão e o Classic (folha comunitária `BeldoActions`) fica 0,125 unidade acima; a primeira validação (antes do streaming) tinha os dois na mesma altura. Nada alterado. Resultado antigo em `gpu-result.before-recheck.json`.

## 2026-12-08 — Laços da torre (CPU) e arte do título liberada
- **Torre, 6 ajustes sem mudar comportamento:** (1) `PlannedCell` usa índice por ator (`_turnIntentIndex`, preenchido em `AddIntent`, limpo em `ClearTurnIntents`) em vez de percorrer todas as intenções em cada teste de passo; (2) teste de pulo entre blocos calculado uma vez por fase (`TurnHasHop`, zerado ao iniciar a apresentação) em vez de todo quadro para todos os atores; (3) `EnemyMoveStep` usa um delegate em cache (`EnemyStepOpen` + campos) no lugar da função local que alocava closure e delegate por monstro por turno (`Consider` já não alocava: é chamada direta); (4) componentes do familiar azul (`ActorLocomotionView`/`KewneSpriteView`) em cache por view; (5) "é familiar do grupo" resolvido ao enfileirar a ação (`_monsterSpriteActionParty`, campo `Party` em `_kewneActions`), não mais `IsChildOf` todo quadro; (6) cegueira só refaz `GetComponentsInChildren` quando a hierarquia do Koh muda. Backups em `Validation/TowerLoopCpu/Before`. Regressões SequentialTurns (40), Smoke, PartyWalking (424), FamiliarCommandPriority (200) e MonsterAiParity (17134) passaram; compilação e Console sem erros. Ganho não medido no Profiler.
- **Arte do título:** o JPG de 2880×4320 baixado (≈50 MB na GPU, sem mips) e o fallback serializado na cena ficavam residentes o jogo inteiro. `ReleaseTitleBackground` (MemoryTrim.cs) libera os dois ao começar/carregar o jogo e ao fechar a coleção (galeria/manual) na cidade; o fallback é descarregado assim que a versão baixada chega; a coleção recarrega a arte sob demanda. `Validation/SceneResidency/TitleRelease.cs` passou.
- **Auditoria de residência da cena** (`Validation/SceneResidency/Deps.cs`, `deps.txt`, `groups.txt`): ~70 MB de texturas referenciadas pela cena principal (estimativa do Editor). Mantidos: texturas da cidade capturada (~13 MB, necessárias e trocá-las por área causaria travadas), atlas do Koh/Kewne/Cyclone/Noise (em uso). Candidatos não alterados: `GhoshActions.png` (prefab Ghosh; na torre o Ghosh usa o banco retail `gosh` nos dois estilos, a folha fica só como fallback) e `kewne.png` comunitário 957×819 (`_kewneStatusSheet`, usado só na ficha do Kewne). O pré-carregamento da cidade já para fora da cidade e os assets do 1F são soltos ao entrar na torre.
- **GhoshActions e retrato do Kewne fora da cena (mesmo dia):** `GhoshActions.png` foi movido (com `.meta`, mesmo GUID, via `AssetDatabase.MoveAsset`) para `Resources/Monsters/Authored/` (pasta fora das regras do `CommunityAssetImporter`, importação inalterada) e o `_atlas` do `Ghosh.prefab` foi zerado; quando o banco retail `gosh` falha, `UseGhoshFallbackSheet` carrega a folha por caminho e `MonsterTurnSpriteView.UseAuthoredAtlas` monta os quadros (mesmas regras do `Awake`), em `SpawnActor` e no visitante do 2º andar. O `kewne.png` comunitário virou `Resources/Tower/KewneStatusSheet.png` (manifesto comunitário atualizado); `_kewneStatusSheet` zerado na ReimaginedDemo (cena estava limpa, salva pelo Editor); `KewneStatusSheet()` carrega sob demanda na ficha do Kewne e `TrimAssetMemory` descarrega. Outras cenas (Monsbaiya, MonsterTower, _Recovery) mantêm a referência pelo GUID, que continua válido. `Validation/SceneResidency/SheetsValidate.cs` 11/11 e regressão `GhoshTowerHD` passaram; backups em `Validation/SceneResidency/Before`.
- **Custo por quadro de atores distantes/fora da câmera (medido, sem mudança):** `Validation/OffscreenCost/Bench.cs` (Editor/Mono, chamadas por reflexão): monstro ≈5,6 µs por quadro (view 1,4, profundidade 1,7, sombra 2,1, locomoção 0,4), morador ≈5,7 µs. Com 15 monstros ≈0,08 ms e 40 moradores ≈0,23 ms por quadro, num limite superior (IL2CPP deve ser mais rápido); a renderização de quem está fora da câmera o Unity já descarta. Na cidade quase todos os moradores têm rota de um ponto só (ficam parados); só as crianças da fonte e cenas roteirizadas andam, e o movimento é barato (tabela de paredes + retângulos). Pular animação/movimento de distantes economizaria menos de 0,3 ms e arrisca quadro velho/sombra atrasada ao entrar na tela: não implementado.

## 2026-12-09 — Captura de Profiler de uma sessão real (Claude)
- Ferramenta: `Assets/Editor/ProfilerSessionCapture.cs` (diagnóstico; só roda com EditorPrefs `AD.ProfilerCapture` = true, ligado/desligado por eval). Agrega todos os quadros do Play no Editor em `Validation/ProfilerCapture/session.txt` (tempo por área, custo por marcador, GC, travadas >25 ms). O dono jogou ~12.300 quadros (título, cidade, interiores, torre). Flag desligado ao fim.
- Regime normal está folgado: PlayerLoop p50 10 ms / p95 12 ms, dos quais ~8 ms são espera da GPU/apresentação (`WaitForLastPresentation`); scripts do jogo somam <1 ms por quadro. Se é vsync ou GPU não foi medido (sem GPU profiler).
- Travadas encontradas (Editor; tempos de carga síncrona do Editor exageram em relação ao WebGL): transições sob fade (`PlayKohCollapse` 1,26 s com GC.Collect e carga da cidade, `LeaveInterior` 80–90 ms, `LoadInterior` 50–110 ms, `LoadCheckpoint` 175 ms); durante o jogo: `MonsterTurnSpriteView.OnEnable/Awake` 26–111 ms ao surgir monstro (1ª decodificação do atlas HD 25–40 ms + JSON/Sprite.Create 1–8 ms por instância, `Validation/ProfilerCapture/SpawnCost.cs`), `TrollEquipmentView.LateUpdate` 35 ms (recoloração CPU da folha Classic, refeita sempre que a última referência é liberada), `KewneSpriteView.OnEnable` 44 ms (recolore 3 folhas Classic mesmo no Redesigned), `KohSpriteView.LateUpdate` 49 ms de leitura síncrona (1º uso de um banco de ações HD), `TowerGameController.LateUpdate` até 74 ms em `Loading.LockPersistentManager` (carga síncrona competindo com carga assíncrona perto de portas). GC: 700 MB alocados na sessão, 101 MB só em `Texture2D.GetPixels32`; GC alocado em quase todo quadro (parte é do Editor). Nenhuma correção aplicada nesta etapa.
- **Correções aplicadas (mesmo dia):** (1) `MonsterTurnSpriteView.Reimagined`: layout e sprites HD agora são compartilhados por espécie (`SharedHdPresentation`, refeitos se o atlas mudar; `TrimSharedHdPresentations` em `TrimAssetMemory`); `PreloadHdPresentation` + `TowerGameController.HitchPreload.PreloadFloorMonsterArt` (chamado ao montar o andar) aquecem atlas, máscara e sprites de todas as espécies possíveis do andar (Troll: as 4 variantes de equipamento; segunda torre: os 4 grupos). (2) No Redesigned, a recoloração CPU das folhas Classic RGB (`MonsterTurnSpriteView.PaletteAtlas`, Troll/Cyclone/Noise/Ghosh) e das três folhas do Kewne (`KewneSpriteView.SetPalette`) é adiada enquanto o HD está visível e feita ao trocar para Classic ou se o HD faltar (`ResolveDeferredClassicPalette`). (3) `MonsterPalettes.Release` não destrói mais a recoloração na última liberação: fica em cache até `TrimUnreferenced` (troca de área). (4) `StartKohActionPreload` (início do jogo e troca de estilo) carrega em segundo plano, com `Resources.LoadAsync` prioridade baixa, os 12 bancos de ações HD do Koh e os mantém residentes no Redesigned. `Validation/HitchFixes/Validate.cs` 13/13 (segunda instância reaproveita 60 sprites em 0,15 ms); `PaletteShader/View.cs` atualizado para o novo contrato do cache e passou; NoiseSleepSwap e PaletteShader/Kewne passaram. Falhas pré-existentes, não causadas por isto: TrollHD/KewneHD esperam atlas 3840 (agora 2880) e PulunpaSleep compara com uma folha Classic regerada em 2026-12-08. Backups em `Validation/HitchFixes/Before`. Ganho não medido em nova sessão de Profiler.
- **Gravação profunda (mesmo dia, `session-deep.txt`, flag `AD.ProfilerCapture.Deep`, desligada ao fim):** o gravador ganhou modo profundo e uma lista de cargas bloqueantes com o caminho completo. Achados: (a) no jogo na cidade, `TownCatAndBirds` trocando sprite esperava 40–93 ms em `Loading.LockPersistentManager`: a thread de carregamento segura essa trava enquanto lê um objeto grande de um `Resources.LoadAsync`, e toda troca de sprite na thread principal espera. O pré-carregamento assíncrono dos bancos do Koh (feito horas antes) causava isso e foi trocado por carga síncrona de 4 bancos por transição de área (`LoadKohActionBanksInTransition` em `TrimAssetMemory`, sempre atrás do fade; 3 transições carregam os 12). (b) `GroundedIdlePivot` lia o atlas inteiro de volta da GPU (210 ms profundo ao criar os Nyuels da pista): agora lê só a faixa das duas colunas de idle (`MonsterPalettes.ReadPixels(source, RectInt)`, pixels idênticos; 27–33 → 4–8 ms no Editor). (c) `HasHomeRoofAccess` lia PlayerPrefs com concatenação de string várias vezes por quadro ao andar: valor guardado por quadro (`CachedHomeRank`). Outros achados não alterados: decodificação síncrona do Aura Bike HD na primeira invocação (28 ms no Editor; no WebGL é assíncrona) e o pré-carregamento assíncrono do 1º andar (`PreloadFirstFloorEmbeddedAssets`) também usa `Resources.LoadAsync` na cidade e pode causar a mesma espera, mas só com o Koh parado e com assets menores. `Validation/HitchFixes/StripReadback.cs` (3 atlas idênticos), `KohBanks.cs` (4/8/12, nada no Classic) e `Validate.cs` 13/13 passaram.

## 2026-12-09 — Ações do Koh e mecânicas de monstros (Claude)
- **Golpe HD do Koh:** `Resources/Reimagined/Tower/KohActionsHD/hit.png` era uma folha antiga de carregar (3648x960, 19 colunas), então o carregamento recusava e o golpe no Redesigned caía no Classic. Restaurada a folha aprovada `koh-hit-hd-3x.png` (1728x960). Backup em `Validation/KohHitHD/Before`. `Validation/KohActionsHD/Validate.cs` passou (441 células; o validador agora confere só o X do pivô em lift/bag, que usam grounding medido desde 2026-12-05).
- **Andar carregando no Classic:** as colunas 12..14 da segunda passada não existem no Classic (o `Awake` não cria esses quadros) e o sprite ficava nulo nas fases 5..7. Agora o Classic repete os quadros nativos 8..10 (`KohSpriteView.PresentBody`). `Validation/KohCarryClassic/Validate.cs` passou (128 seleções).
- **Quick (segunda decisão):** monstros acelerados (status Speed positivo, Picket, talento Quick) agora agem duas vezes por turno: nova fase `QuickMonsters` depois de todos os monstros (`TowerGameController.SequentialTurns.cs`), em que só eles planejam de novo (podem andar e atacar no mesmo turno). A casa extra grátis de `ApplyFastMovement` foi retirada para monstros, exceto a fuga de dois passos do ladrão; ladrão com item roubado não recebe a segunda decisão. Os contadores de fim de turno rodam só na última fase. Koh e familiares acelerados continuam com a casa extra. Mudança de comportamento: o Picket agora pode chegar e atacar/roubar no mesmo turno.
- **Fúria do Tyrant:** antes, um Tyrant sorteado anunciava "ficou furioso" a cada golpe. Agora (decomp `tyrant/handle_kill_actor_clear_flags...`, `run_the_actor_s_eight_step_sink...`, `advance_a_timed_actor_animation_applies_completion_effects.c`) a fúria é uma ação própria, uma vez (sorteio único 1/32, ciente do Koh), sem MP, som 0x51C; depois todo golpe furioso custa 8 MP e usa som 0x809, sem multiplicar o dano. Familiar Tyrant: o comando transforma na primeira vez e depois dá o golpe furioso. Estado limpo em `ResetSpeciesActions`. O status nativo 0x1A (8..15 turnos) não tem efeito identificado e não foi portado; os pulos usam a pose de magia.
- `Validation/MonsterMechanics/Validate.cs` passou (26 checagens: dois golpes do monstro acelerado com os contadores uma vez só, inimigo normal sem fase extra, transformação única e custo do golpe furioso). Regressões SequentialTurns, PartyWalking, MonsterAiParity (17134), FamiliarCommandPriority, WindCrystalTurn e PickupLog passaram; compilação e Console sem erros. Não testado em Play. Backups em `Validation/MonsterMechanics/Before`.
- Continuam abertos (sem fonte suficiente no decomp ou dependentes de variantes): revelação do Stealth, emergir do U-Boat, Pulunpa A7/A8, Manoeva, sequência visual do Killer, warp do Garuda, Glacier/Blume/Zu/Kraken/Baloon (`Documentation/MonsterAiCorrections.md`).

## 2026-12-09 — Stealth, U-Boat, Manoeva e bloco do Glacier conforme o decomp (Claude)
- **Stealth:** a invisibilidade só termina quando os monstros do andar são revelados (flag de andar 4 `FLOOR_MONSTERS_VISIBLE`, ligada pela Lupa de monstros/Lupa total/Óculos-estrela; `stealth/update_entity_callbacks_and_floor.c`). Atacar ou levar dano não revela mais (`effect/screen/change.c` trata o Stealth invisível como atacante normal); a regra antiga "até atacar ou sofrer dano" era provisória. Com o andar revelado ele não some e não nasce invisível. `RevealAllInvisible` em MonsterSpecials, chamado nos três pontos que ligam `_seeMonsters`.
- **U-Boat:** submerso, quando decide golpear (Koh a 1 casa) emerge e golpeia no mesmo turno (`u_boat/begin_actor_exclusive_action.c`, modo 1); sem MP emerge e o turno acaba (modo 0). Antes emergir sempre gastava o turno.
- **Manoeva:** disfarce pelo nível de nascimento (`spawn_manoeva.c`): < 10 nada, 10..19 só itens, 20+ monstros e itens; copia a casa à frente, sem sorteio nem exigir ver o Koh, e só quando não tem alvo para enfrentar (`check_forward_target`; campo `_speciesHasEngageTarget` setado pelo planejador). Substitui o limiar de andar 16 (palpite). Reversão ao atacar/levar dano (pedido do usuário) mantida; familiar usa o mesmo limite de nível.
- **Glacier:** o bloco de gelo calcula o dano com `Combat.ResolveSpellDamage` (poder 7 + nível, elemento água contra o elemento do alvo e do escudo), como `apply_attack_power_and_element_effects` no original; sem elemento o valor é idêntico ao anterior.
- `Validation/MonsterMechanics2/Validate.cs` passou (18 checagens). Regressões MonsterMechanics, MonsterAiParity (17134), SequentialTurns, PartyWalking, FamiliarCommandPriority e MonsterTraits passaram; compilação sem erros. Os erros "Destroy may not be called from edit mode" no Console vêm do teste (mergulho/efeitos fora do Play), não do jogo. Não testado em Play. Backups em `Validation/MonsterMechanics2/Before`.
- Continuam sem fonte suficiente: Pulunpa A7/A8 (campo ligado por roteiro fora do módulo da espécie), sequência visual do Killer e warp do Garuda (precisam de arte nova), detalhes de Blume/Zu/Kraken/Baloon além do seletor já portado.

## 2026-12-09 — Teste dos itens do HANDOFF (Claude)
- Rodados os 204 validadores `Validate*.cs` seguros no Editor parado (sem Play, saves ou PlayerPrefs; deixados de fora FirstFloorPreload, ProximityPreload, HutAuraHD e WebBuildBudget/EmbeddedAtlasFix). 87 passaram. Os outros 116 conferem valores exatos de versões anteriores (atlas movidos para streaming/75%, idles acalmados, PNGs virados blob, arte do Koh refeita); lista e motivo em `Validation/StaleFixtures.md`. Não usar como evidência.
- Novo `Validation/HdArtContract/Validate.cs`: carrega cada folha HD como o jogo carrega e passa pelo `ValidateHdLayout`/`ConfigureArt` reais. Passou: 51 folhas de monstros (3.931 quadros, 48 máscaras), 46 espécies referenciadas e 100 bancos de residentes.
- **Bugs corrigidos:** (1) NullReference do Beldo (`MonsterTurnSpriteView.Beldo.cs:192`) e (2) do `TownBridgeTop`: recompilar com o jogo rodando mantém os arrays (serializados) e apaga o dicionário de clipes / os índices espaciais; agora a view do Beldo e `LoadTownWallSurfaces` refazem o que falta (forma do Beldo preservada, tabela de chão sem duplicar). `Validation/ReloadRecovery/Validate.cs` passou (9). (3) Borda sul do aro da roleta bloqueada pela grade de alturas do cassino: `RetailTownGroundOpen` aceita a superfície da roda nos interiores (subir do chão continua bloqueado por `RouletteObstacleTop`); `Validation/RouletteCorrections` atualizado (carrega a grade real da sala; o ponto que encosta na rampa de madeira segue a regra da rampa) e passou. (4) `RetailTownResidentSpriteView` se desinscreve dos eventos de estilo se já foi destruído (um teste deixava um destruído inscrito e quebrava todos os seguintes).
- Desfeito: `Validation/TitleCrystalHD/Validate.cs` reaplicava importação e revertia a compressão WebGL do `Title/RetailEffects/Crystals.png` (DXT5 → RGBA32); `.meta` restaurado.
- Offline: 397 folhas indexadas sem dano; ffprobe confirma cor declarada e primeiro DTS 0 nos vídeos; auditoria das folhas de ação igual à documentada.
- HANDOFF: 50 itens fechados (verificados por teste, corrigidos ou superados) e um item consolidado com o que não tem fonte ou só pode ser visto jogando. Ficam 192 "needs test" que dependem de conferência visual em partida (não controlo o Play). Backup do HANDOFF anterior em `Validation/HdArtContract/HANDOFF.before-close.md`.

## 2026-12-09 — ReimaginedDemo limpa e menos coisa carregada na abertura (Claude)
- A cena tinha 30 objetos de teste soltos: 15 do lote de validadores de hoje, que falharam antes de limpar (Octopus dumpling stall / TshirtStall / KimBig / KimLittle / Save icons / Title crystal / CatBird / shield isolated validation, que só existiam na cena aberta), e outros já salvos no arquivo por sessões anteriores (15 "Aura Bike tire contact", "Temple collision validation" com um segundo TowerGameController inativo, "Temple test room", "Test Koh", "aniki GPU validation"). Removidos; a cena salva só tem Main Camera, Key Light e Tower Game Controller (arquivo 107 → 28 KB). Nada referenciava esses objetos; os componentes mantidos não mudaram. Backup em `Validation/SceneCleanup/ReimaginedDemo.before.unity.txt`.
- Saem da abertura (carregados pelo caminho na primeira vez que são usados): folha do elevador (campo `_elevatorSheet` da cena zerado; `EnsureElevatorSprites` já recarregava), `CycloneActions`/`NoiseActions` (movidos com o mesmo GUID para `Resources/Monsters/Authored/`, `_atlas` dos prefabs zerado, `MonsterTurnSpriteView.Awake` carrega por `AuthoredAtlasName`) e `KewneIndexedActions` (mesma pasta, `_retailActionsAtlas` do prefab zerado, `KewneSpriteView.SetPalette` carrega). Texturas puxadas pela cena: 57,2 → 28,6 MB (`Validation/SceneResidency/deps.txt`).
- `Validation/SceneCleanup/Validate.cs` passou (428 checagens: 3 raízes, nenhuma dependência dessas folhas, cada uma carregada e aceita no Classic e no Reimagined). Compilação e Console sem erros/avisos. Não testado em Play.
- Atenção para testes: validadores que falham no meio deixam objetos na cena aberta; conferir as raízes da cena (Validation/SceneCleanup/Inspect.cs) antes de salvar.

## 2026-12-09 — Som da armadilha Fedor (Claude)
- `_Redesigned assets/SFX/stenchtrap.mp3` copiado para `Resources/Sfx/Retail/TrapStench.mp3` (importado como os outros sons de armadilha: Vorbis, CompressedInMemory, qualidade 0,8; 1,06 s estéreo) e ligado em `TrapCue` (`TowerGameController.TrapSounds.cs`, cue "Stench"). Toca ao ativar a armadilha nos dois estilos (fica fora do caminho Reimagined porque o Classic não tinha som). `Validation/StenchTrapSound/Validate.cs` passou; não ouvido em partida.

## 2026-12-09 — Moedas de IA por colar no mobile (Claude)
- Ícones de `_Redesigned assets/icons/AI-icon` (ai-follow, ai-wait, ai-aggressive, ai-attack, ai-mix, ai-prefermagic) instalados em 128 px em `Resources/Reimagined/UI/Hud/` (só Redesigned); `collar_red/collar_blue` em `Resources/UI/Hud/` (copiados do ícone Reimagined dos colares, nos dois estilos). No Redesigned o botão de familiar usa ai-follow/ai-wait; o Classic mantém follow/wait. `SettingsGearVisual.IconSprite` agora guarda o cache por estilo.
- Torre: dois botões, um por colar (`familiar` = vermelho, novo controle `familiarBlue`, bit 15 do `MobileGameInputDevice`; o azul é cópia do botão autoral feita no Build), numa quarta linha da grade (vermelho no meio, azul à direita), com o ícone do colar acima de cada um. Cada botão só aparece com familiar vivo no colar. Mostra a ordem que o toque dá (Esperar enquanto segue, Seguir enquanto espera).
- **Toque rápido** alterna só aquele familiar entre seguir (a IA dele) e esperar. **Segurar 0,45 s** abre a lista de comandos só daquele familiar (`_commandSingleCollar` evita passar ao familiar azul). Ao mudar, o ícone gira como moeda para a esquerda (0,32 s, `MobileCoinFlip.cs`) e mostra o novo como verso. Lógica em `TowerGameController.FamiliarCollarButtons.cs`. A tecla J (teclado/controle) continua alternando os dois juntos.
- `Validation/FamiliarCollarButtons/Validate.cs` (32 checagens, prefabs reais, dois estilos) e `Logic.cs` (6) passaram; testes mobile antigos passaram (MobileControls atualizado para 16 botões). Não testado em aparelho.

## 2026-12-09 — Sem golpe nem passo na diagonal pelo canto de parede (Claude)
- Pedido: num L com uma unidade em cada ponta e parede na junção, nenhuma pode ferir a outra nem andar por ali. Original (`level/tile.c` `check_diagonal_side_height`, usada no ataque e no passo): a diagonal é recusada quando uma casa lateral tem tile e não há superfície abaixo da altura do atacante − 0x20.
- Causa: o remake só considerava parede o tipo 3, e nos andares gerados nenhum canto usa esse tipo (medição em 30 andares, `Validation/DiagonalCorner/Stats.cs`: tipos 11–18, 81–93, 115 etc., topo 64+ acima do chão). Na prática quase nenhuma diagonal era bloqueada.
- `RetailTowerFloor.BlocksDiagonal(x, y, alturaDoAtor)`: bloqueia se Kind != 0 e o topo da casa lateral fica mais de 0x20 acima de quem age. Vazio, água e chão mais baixo não bloqueiam. `IsDiagonalSideWall` usa isso, o que cobre `CanStrike` (golpes de monstros/familiares, inclusive confusos) e `CanTowerStep` (todo movimento: Koh, familiares, monstros, ladrão, chegada). O golpe do Koh (`TryTowerAttack`) não checava canto nenhum: agora só acerta se `CanStrike` aceitar (o golpe sai e erra), o que também aplica a ele o limite de altura de 2 blocos que a IA já usava.
- Aproximação: a altura lateral é a superfície do topo da casa, não a amostra exata do original a partir da altura do atacante.
- `Validation/DiagonalCorner/Probe.cs` passou: 1.319 diagonais por canto em 30 andares gerados, 0 golpes e 0 passos aceitos. Regressões PartyWalking, SequentialTurns, TowerArrival, MonsterAiParity, FamiliarCommandPriority e MonsterMechanics passaram. Não testado em partida.

## 2026-12-09 — Moeda de IA mostra a IA atual do familiar (Claude)
- A moeda de cada colar passa a mostrar o comportamento atual: esperando (botão ou IA Parado) = ai-wait, Seguir = ai-follow, Atacar direto = ai-attack, Atacar agressivo = ai-aggressive, Mix = ai-mix, Preferir magia = ai-prefermagic (`CollarIconName`). Gira sempre que muda; se mudou com os botões escondidos (menu de IA aberto), gira quando eles voltam. No Classic, ícones wait/follow. `Validation/FamiliarCollarButtons` atualizado e passou (37 + 6).

## 2026-12-09 — Armadilha de explosão igual ao original (Claude)
- Original (`dungeon/effect/trap.c`: `create_five_part_target_effect` + `advance_trap_effect_and_process_collisions`): o centro causa dano de poder 12; quatro partes (direções 0/2/4/6, cruz sem diagonais) avançam uma casa por tick durante 8 ticks, com dano de poder 6 em cada casa, e apagam o objeto do chão (armadilha) e o item que encontram. Paredes não param os braços. O nível usado é o do Koh.
- Antes o remake atingia só as 5 casas da cruz pequena com poder 10 (nível da vítima). Agora `BombTrapCells` (33 casas), `DestroyBombedObjects` (item, loot/salvage, armadilha e marcador; o centro não apaga nada, como no original) e `DamageFromBomb` em `TowerGameController.Traps.cs`; o familiar azul também é atingido. A animação (Classic e Reimagined) cobre a cruz inteira, sem desenhar dentro de paredes. Fenda/Elevação continuam com a cruz pequena.
- Aproximações: o dano sai todo no mesmo instante (o original espalha em 8 ticks); a altura do item/alvo não é comparada.
- `Validation/BombTrap/Validate.cs` passou (5 checagens). Não testado em partida.

## 2026-12-09 — Armadilhas de Elevação e Fenda iguais ao original (Claude)
- Tabela de handlers de armadilha achada no `DUNGEON.BIN` (offset 0xF9B88, ids 0..19): Fenda (id 15) → `check_linked_entity_or_global_override` (desce) e Elevação (id 16) → `check_trap_record_or_global_override` (sobe); ambas chamam `create_dual_grid_trap_effect` (`dungeon/effect/trap.c`).
- Original: quadrado 5x5 em volta da armadilha; cada casa muda 1 a 3 níveis sorteados (`random_dungeon_range_16(1,3)` × 0x20); sobe/desce em 32 ticks (som 0x818 a cada 8), fica 16 turnos (contador que anda com a flag de turno, a mesma dos tiles temporários) e volta em 32 ticks. Enquanto um efeito desses está ativo, outra Fenda/Elevação não faz nada (flags de andar 0xC0000000).
- Antes o remake usava a cruz de 5 casas, 1 nível fixo e 20 turnos. Agora `ChangeTrapTerrain` (`TowerGameController.Traps.cs`) segue o original (`TerrainTrapTurns` 16, `_terrainTrapUntil`). Adaptação: paredes e a casa do elevador não se mexem (o original move o quadrado inteiro).
- `Validation/UpheavalTrap/Validate.cs` passou (29 checagens, alturas 1/2/3 níveis observadas). Não testado em partida.

## 2026-12-10 — Garotas HD (Patty restaurada, proporções), Cherrl enfermeira, minimapa por toque (Claude)
- **Cherrl:** o banco `cheril` (F_act_cheril) é a roupa de enfermeira (touca branca, avental), e `RetailResidentBanks.Apply` usava esse banco em qualquer estágio da rota depois do 0. Agora ele só entra com `CherrlWearsNurseOutfit()` (estágio ≥ 10 e flag 4605 Fp_cheriru_kangofu). Antes disso, ou no final sem enfermagem, ela usa as roupas dela: `cheril_bed` (segurando o Chappy) ou `cheril_window` (xale) enquanto o brinquedo está jogado e não devolvido. A volta para casa do fim do jogo também passa por essa regra.
- **Patty HD (pedido do dono):** a cabeça parada vinha das estabilizações (StableFrontHair-v2 e a passada lado/costas de 2026-12-02, que colavam a mesma cabeça em todos os quadros), e a lentidão vinha de 36 ticks/s. `Tools/restore_patty_original_hd.py` remonta a folha a partir da arte de 30/11 (`ArtExperiments/PattyHD/FullSheet-v1`, reduzida para células de 324), usa 60 ticks/s com os clipes nativos (o idle de costas volta a animar 17/31/32) e reescala só os quadros fora da proporção do Classic (25, 26–30, 31–35), mantendo os pés no lugar. Blob refeito com o encoder compartilhado. Backup em `Validation/PattyRestoreOriginal/Before`. **Não rodar de novo** `stabilize_patty_*`, `install_patty_hd.py` nem os scripts de cabeça da Patty: eles desfazem isso.
- **Proporções (Nico, Selfi, Vivian, Mia):** `Tools/fix_resident_hd_frame_scales.py <banco>` compara a altura de cada quadro HD com o quadro Classic correspondente e corrige com `frameScales`/`framePivots` (pés mantidos) só os que fogem mais de 5% da mediana. Corrigidos: Nico 32–35 e 47; Selfi caminhada lateral 16–23 e 32–39 (8% maior que parada; escala única de 0,938 por direção para não tremer); Vivian 1, 2, 19, 25, 27 e 34; Mia 31 e 32. Só JSON, nenhum pixel alterado. Backups em `Validation/GirlsFrameScale/Before`. Reinstalar esses bancos apaga o ajuste (rodar a ferramenta de novo). Mantidos como no original: livro da Mia no peito só ao andar; caminhada da Mia com 2 ticks por quadro (nativo). Mantidos por pedidos anteriores: idle calmo de Nico/Selfi e toque do pé da Vivian.
- **Minimapa:** o botão Mapa saiu da grade mobile da torre (`MobileControlsOverlay.ApplyTowerGrid`). Tocar ou clicar no minimapa (`TryMinimapPointerTap`, `MinimapPanelRect`) abre o mapa cheio, igual a segurar M; com ele aberto, qualquer toque fecha. Toques nos controles mobile, pinça, inventário, diálogo e configurações são ignorados; o toque usado é consumido para o GUI não agir sobre ele. M continua funcionando.
- Compilação sem erros; `Validation/HdArtContract` passou (100 bancos de residentes); `Validation/MobileTowerLayout` confirma o Mapa escondido; Console sem erros. Não testado em partida.

## 2026-12-10 — Bases para gerar HD: Beldo com o braço do Kewne, Nico (poses novas), Guy e pai da Nico (Claude)
- `Tools/hd_frame_base.py`: mesmo método das bases do Koh e do Kewne (pixels originais exatos, guia Scale2x, regiões por cor original, contorno, máscara, paleta, layout e verificador de IoU), generalizado para bancos em grade (moradores) e atlas compactado (Beldo). Uma folha por clipe: linhas = direções, colunas = quadros únicos na ordem do clipe; clipes cujos quadros já saíram em outro são pulados (`layout.json` → `reusedClips`). Saída em `ArtExperiments/HDBase/<base>/`, com `README-GPT.md` explicando como gerar e conferir.
  - `beldo_arm`: `Tower/Retail/Beldo/Boss` (os retângulos do JSON têm origem embaixo à esquerda, como no Unity), 233 quadros em 11 clipes (braço do Kewne: stand2, attack2, laugh2; fusão; invocação da espada; forma com espada: stand3, walk3, attack3, laugh3, spell3; espada cravada), 8 direções desenhadas, célula 96 (pivô 48, 84) → 768 px.
  - `guy` (`gy`, 60 quadros, 8 direções, 768 px), `nikotiti` (pai da Nico: o único banco de morador em uso que ainda não tem HD; 21 quadros, 512 px) e `nico` (48 quadros de referência, 512 px).
  - Verificar: `python Tools/hd_frame_base.py check <base> <clipe> <folha.png> --snap <saida.png>` (alvo IoU ≥ 0,80). A guia Scale2x passa com 1,0.
- **Poses novas da Nico** (`poses nico` → `ArtExperiments/HDBase/nico/new-poses/`): 7 poses tiradas dos retratos aceitos (aceno, tímida, caixa de entrega, pensando, emburrada, brincalhona, de costas olhando por cima do ombro), com as vistas pedidas (frente/lado/costas). Inclui identidade (idle HD e Classic), recortes dos retratos, modelo com a silhueta do idle em cada célula, linha dos pés e topo da cabeça, `pose-plan.json` e o verificador de proporção `posecheck` (altura ±6% do idle da mesma vista, pés a até 4 px do pivô). Não existem no original; são poses do remake. Limite: o cabelo do idle HD já encosta no topo da célula de 288 px, então mãos erguidas ficam ao lado da cabeça.
- Nada instalado no jogo; são só bases para gerar a arte.

## 2026-12-10 — Auditoria da silhueta do Koh caído HD (Claude)
- Comparada célula a célula a folha HD `KohActionsHD/sleep.png` (8 colunas × 5 direções) com a Classic `Tower/koh-retail-sleep.bytes`. Erros: linha 3 (diagonal de costas) colunas 4–5 com os joelhos encolhidos e a luva no joelho ao lado do rosto (o Classic tem as pernas estendidas); linha 3 coluna 7 (pose final parada) com uma perna/bota extra saindo sob a cabeça; linha 2 coluna 7 (pose final de lado) com o rabo de cavalo virando um balão com faísca. As demais 36 células seguem a silhueta do Classic. Nada alterado: precisa regenerar as 4 células (item aberto no HANDOFF).

## 2026-12-10 — Menu sem pulos, portinha, 6 saves, toque no menu (Claude)
- **Pulos ao navegar:** a linha focada ganhava o prefixo "› " no texto. Rótulos longos ("Correr automático") encolhiam para caber e os botões centralizados (Efeitos gráficos, Mapeamento, Voltar ao título) deslocavam. Agora o marcador "›" é desenhado na margem à esquerda (`DrawHudFocusMarker`, HudForm.cs) em `HudFormLabel`, `FocusedHudButton` (Settings.cs, linhas 5–8) e nos botões da página Menu do título (`DrawTitleSubButtonCore`). O texto não muda com o foco.
- **Portinha:** "Voltar" da página Menu do título e do cabeçalho do Manual/Galeria virou a porta animada (`DrawDoorIcon`, botão de 64 px no cabeçalho). Confirmação de novo jogo e lista de saves mantêm o texto.
- **Saves:** `SaveSystem.SlotCount` 4 → 6 (chaves `ad_checkpoint_4/5` novas; a lista já rolava).
- **Toque/clique no menu:** os controles mobile continuavam visíveis com as Configurações abertas no jogo; o analógico 2× e a grade da direita cobriam as linhas e `BlocksGuiEvent` engolia os cliques/toques ali. `MobileControlsWanted` agora esconde os controles com `_settingsOpen` (escondidos não bloqueiam nada).
- Compilação sem erros, Console sem erros; MobileVisibility e MobileTaps passaram; `Validation/SettingsFocusJitter/Wanted.cs` passou. Backups em `Validation/SettingsFocusJitter/Before`. Não testado em partida nem em aparelho.

## 2026-12-10 — Texto ao voltar da espera mostra a IA do familiar (Claude)
- Ao sair de "esperar" (toque na moeda do colar ou tecla J), a mensagem dizia sempre "vai acompanhar você", mesmo quando a IA retomada era outra. Agora `FamiliarAiResumeMessage` (FamiliarOrders.cs) diz a IA real: ficar parado, acompanhar, preferir magia, atacar diretamente, atacar agressivamente ou Mix Magic; com os dois colares (J), uma linha por familiar. "Vai esperar aqui" não mudou. Compilação sem erros; `Validation/FamiliarAiMessage/Validate.cs` passou (6 textos distintos). Backups em `Validation/FamiliarAiMessage/Before`.

## 2026-12-10 — Configurações: pulo real das linhas, sem "voltar ao título" no título, roda do mouse nos sliders (Claude)
- **Causa real do pulo:** `HandleSettingsInput` forçava `_settingsScroll.y = (linha − 3) × 35` a cada movimento do cursor. A partir de Correr automático todas as linhas subiam, mesmo cabendo na tela, e voltavam no quadro seguinte (o `EndHudForm` prendia a rolagem em 0). Agora `KeepSettingsRowVisible` (Settings.cs) só rola quando a linha selecionada está fora da área visível, e só o necessário.
- **Aberto pela tela de título:** a linha "Voltar à tela de título" não aparece (`SettingsOfferReturnToTitle` = `_titlePage == Closed`); o cursor pula da linha 6 para a 8 e vice-versa.
- **Roda do mouse:** `HudFormSlider` trata `ScrollWheel` sobre a linha do slider (5% por clique, para cima aumenta) e consome o evento, então a lista não rola junto; fora dos sliders a roda continua rolando a lista. Vale para volume e sliders de gráficos.
- **Último item das listas com barra de rolagem:** o limite da rolagem era exatamente conteúdo − área visível. Nas listas que rolam por linha (saves, debug, familiares, fusão...) o valor era arredondado para baixo, e a última linha, meio cortada, não era desenhada (`HudFormRow` pula linhas parciais). `EndHudForm` (HudForm.cs) agora soma um respiro embaixo quando a lista precisa de barra (uma linha nas listas por linha, 40 px nos formulários) e arredonda o limite para cima em linhas inteiras.
- Validação fora do Play: `Validation/SettingsFocusJitter/Keep.cs` (rolagem só quando a linha sai da tela, opção do título) passou. Roda nos sliders e último item visível em listas de 7×89, 9×35 e 20×31 passaram numa janela temporária do Editor com OnGUI real (código em `SettingsGuiCheck.cs.txt`, janela removida depois). Compila sem erros. Backups `*.round2` em `Validation/SettingsFocusJitter/Before`.


## 2026-12-10 — Koh caido HD quatrocels
Imagegen redesenhou r3c4/r3c5 compernasestendidas ebracosafrente,r3c7 sembotaextra,r2c7 comrabodecavaloreal. Indiceszerobased conforme evidenciaatlas/handoff. Primeiratentativa atlasinteiro descartada(alterououtrasposes/fundo);segundageracao4recortes transparente em ArtExperiments/KohSleepFix/generated-four.png,pack.ps1 registra centro e bottomalpha32 originais e largura140px,nadaforadas4cels;result.json outsideTargets0. Instalado somenteResources/Reimagined/Tower/KohActionsHD/sleep.png1536x960,meta/pivos/timings/Classic intocados. Before,targets,registration,promptcontextonochat. Demais36cels pixelidenticos. Artevisualmenteinspecionada,naoGPU/animacaoEditor;validacaonojogo pendente porqueCLI/Pipeline indisponiveis. RegerarTools/build_koh_action_hd.py podereporarteanterior:reaplicar pack.ps1 e copiar sleep-corrected.png aposinstaller.

## 2026-12-10 — Coelhinha do cassino sem "sanfona"; roda do mouse nos menus (Claude)
- **Atendente do caça-níqueis (`SlotAttendant`, a das orelhas de coelho):** na arte HD os quadros parados (2 frente, 12 costas) foram desenhados ~13% maiores (cabeça e colete mais largos) que os quadros de passo ao lado (1/3, 11/13). A espera alterna entre eles e ela crescia e encolhia. `Resources/Reimagined/Town/Residents/SlotAttendant.json` ganhou `frameScales` 0,93 nesses dois quadros e `framePivots` com os pés no mesmo lugar (cabeça 61/62 contra 57–59 dos vizinhos). Pixels intactos; os quadros de lado já seguiam a proporção do Classic (que também "respira" 1 px). Prévia comparando 1,0/0,93/0,90 conferida. Backup em `Validation/SlotAttendantScale/Before`.
- **Roda do mouse nos menus (`TowerGameController.MenuWheel.cs`):** com inventário (itens, familiares, ações de item, IA e comandos), lojas (Barry, Fur, loja de monstros), carpintaria ou escolhas de diálogo abertos (pratos da Patty, loja do Jorda etc.), cada clique da roda move a seleção uma linha (para cima = linha anterior). Nesse quadro a câmera não dá zoom e a lista não rola junto (`EndHudForm`). Com as Configurações abertas a roda continua nos sliders e na lista. `Validation/MenuWheel/Validate.cs` passou (mouse virtual, 8 checagens). Compila sem erros; Console sem erros.


## 2026-12-10 — Beldo HD com braço de Kewne (Codex, em andamento)

Arte em ArtExperiments/BeldoArmHD (README com fontes e próximos passos). stand2 com oito direções geradas via imagegen e registradas: check oficial 8 células, zero falhas, média IoU .843. Primeira direção de attack2 refeita individualmente: frames 8/134/133/132/131 com IoU .8084/.8524/.8283/.8235/.8227. Primeira geração frontal e primeira linha de ataque foram rejeitadas; arquivos preservados como referência, não instalar. Restam uniformizar roupa entre vistas e completar os outros clipes do handoff, escrever instalador Boss HD e conferir no Editor. Nenhum asset runtime/C# foi modificado, nem houve Play/build/saves. Dependências Pillow/NumPy instaladas apenas na pasta local ArtExperiments/HDBase/python-deps. Graphify conector consultado após falha do CLI local. Não é uma implementação completa.

## 2026-12-10 — Clique esquerdo confirma, direito cancela (Claude)
- `TowerGameController.MouseConfirm.cs` + `MouseMenuInputDevice.cs`: dispositivo virtual de dois botões ligado a Interagir (confirmar) e Cancelar. Um clique que nenhum controle do GUI usou vira um aperto de um quadro dessas ações, então todo menu que já lê Interagir/Cancelar responde sem código próprio. O clique num botão, linha, slider ou campo de texto fica só com esse controle (o `OnGUI` agora registra, por botão do mouse, quando o MouseDown/MouseUp foi usado: `NoteGuiMouseUse`), e a decisão espera um quadro para esse OnGUI rodar.
- Vale em menus e diálogos: configurações, telas do título, inventário, lojas, carpintaria, escolhas, janelas de diálogo, checkpoint e prólogo. Não vale no jogo livre (clique esquerdo não fala com NPC, direito não pula), durante vídeos e a subida do título (onde clique/duplo clique pulam), na captura de tecla do mapeamento e em aparelhos com toque.
- `Validation/MouseConfirm/Validate.cs` passou (7: bindings, esquerdo confirma, direito cancela, clique usado pelo GUI não dispara, nada no jogo livre, aperto solto no quadro seguinte); MenuWheel e MobileTaps passaram. Compila sem erros; Console sem erros. Backups em `Validation/MouseConfirm/Before`. Não testado em partida.

## 2026-12-10 — Roda do mouse em todos os menus; Chão no elevador (Claude)
- **Regra geral da roda (`TowerGameController.MenuWheel.cs`):** o `Update` agora anota em `_inputRoute` para onde foi a entrada do quadro: `Free` (passou por todos os menus: jogo livre, a roda dá zoom), `Minigame` (teatro, fliperama, academia, boliche, corrida, cassino: eles tratam a roda) ou `Menu` (qualquer outro retorno antecipado). No quadro seguinte, com `Menu`, um clique da roda vira cima/baixo da navegação. Isso cobre tela de título, comandos e Change AI do familiar, os dois menus do elevador, rearmar armadilha, opções do item do chão, inventário, lojas, carpintaria, escolhas, depósito, cabana e os demais menus que leem `MenuDirectionPressed`. As Configurações continuam com a roda nos sliders e na lista.
- O clique esquerdo/direito (MouseConfirm) passou a usar a lista explícita `ListMenuOpen` (menus abertos de fato), para não disparar durante animações.
- **Chão (menu da raiz do inventário na torre):** sem a dica "K/L: personagem", e, com o Koh sobre o elevador (normal ou o da segunda torre), abre o menu do elevador (`TryOpenElevatorFromGround`, InventoryMenu.cs) em vez de procurar item/armadilha.
- **Correção extra:** recompilar com o jogo rodando deixava `_hdProperties` nulo e o `ReleaseReimaginedFrames` do Beldo lançava `ArgumentNullException` (5 erros no Console); agora o bloco é criado quando falta.
- `Validation/MenuWheel/Validate.cs` (4), `GroundElevator.cs` (3) e `Validation/MouseConfirm/Validate.cs` (7) passaram fora do Play. Compila sem erros. Não testado em partida.


## 2026-12-10 — Pai da Nico HD pelas guias (Codex)

21 quadros nikotiti refeitos via imagegen, guias nativas idle/walk e revisões individuais. Instalador Tools/install_nikotiti_hd.py mantém IDs, clipes, ticks e espelhamento nativos; atlas runtime 2592x972/célula324, mesmo consumo de textura anterior. Blob DXT5 gzip 415298 bytes (antes388471), mip chain completo verificado, 21 pivôs medidos no alpha comprimido com folga de meio texel HD. Novo JSON próprio Reimagined/Town/Residents/Retail/nikotiti; removido só o alias de texto para ArcadeVisitor, que permanece intacto. Classic PNG/JSON hashes idênticos. Check oficial: idle12/12 médiaIoU.854, walk20/20 média.841, zero falhas. Frame7 normalização +3% altura/deslocamento4pxHD, sem recortar silhueta. ArtExperiments/NikotitiHD contém fontes, Before, conformance/result, atlas e walk-preview.gif. Atlas inspecionado, pacote/mips/clipes/pivôs verificados offline; índice regenerado. Sem C# runtime, Play/build/saves. Editor não validado: status do plugin diz conectado mas só expõe status, CLI ausente. Próximo: conferir idle/caminhada/virada e apoio no Editor; o handoff estava desatualizado sobre ausência de HD (havia blob antigo e JSON por alias).

## 2026-12-10 — Cabana: Retirar/Fundir pelo teclado; porta no Livro dos Monstros (Claude)
- **Monster Hut, ficha do familiar (`_homePanel == 2`, KohHome.cs):** Retirar e Fundir agora têm seleção (`_hutStatusChoice`, destaque do botão). Setas para o lado e a roda (que anda cima/baixo) trocam a escolha; Confirmar executa. O `Update` só marca o pedido (`_hutStatusConfirm`); o OnGUI do mesmo quadro, que tem a lista da cabana, executa a ação. O botão Retirar passou de `CrispButton` para `DrawInventoryFittedButton` (mesmo visual do Fundir, com destaque). Backup em `Validation/HutTakeFuse/Before`.
- **Livro dos Monstros (livro da Weedy):** "Fechar [tecla]" do índice virou a porta animada (`DrawDoorIcon`), botão de 64 px no mesmo lugar.
- Compila sem erros; Console sem erros. Não testado em partida (o painel depende da cena da cabana).

## 2026-12-10 — Novas poses HD da Nico (Codex)

- Seguido HDBase/nico/new-poses: imagegen gerou aceno, timida, caixa, pensando, emburrada, brincalhona e olhar por cima do ombro. 14 vistas, folha 864x2016, cel288, baseline230; posecheck oficial14/14. Fontes/preview/README/backups em ArtExperiments/NicoNewPosesHD.
- Tools/install_nico_new_poses_hd.py acrescenta14quadros/7clipes ao banco HD niko (48->62,2304x2304), manifest e info streamed atualizados somente nesta entrada. Classic, clipes/ticks/pivos/escalas dos48anteriores intactos; blocosDXT5mips0..4 preservados byte a byte; menores regenerados. Cadeia12mips validada; payload830266->1035690bytes.
- Novo TowerGameController.NicoPoses.cs: poses0..5 acompanham retrato nos wrappersNicoTalk/NicoAsk; StoryAsk/CloseStoryPrompt restauram locomocao. Bancos semclipe e cenascrianca/maio nao recebem pose; look_back disponivel sem associar erroneamente ao retrato7decrianca. Gestos sao adaptacoes remake, nao extraidos. Indice regenerado.
- Validacao offline PASS: poses-posecheck.json, validation.json, result.json; folha inspecionada. Compilacao/Console/cena nao testados: ferramentas Unity so status, CLI ausente. Sem Play/build/saves. Proximo noEditor: compilar, seisexpressoes/cancelamento/volta caminhada/troca estilo/look_backmanual.

## 2026-12-10 — Nico segura a caixa esperando doação; bases de poses da Selfi e da Patty (Claude)
- **Nico na praça:** as 7 poses novas (instaladas pelo Codex em `niko`, clipes `pose_*`, ligadas às expressões do retrato em `NicoTalk`/`NicoAsk` por `NicoPoses.cs`) agora também valem antes da conversa. Nos estágios de doação (`NicoFirstDonation`/`NicoSecondDonation`), fora de conversa, a Nico fica com `pose_parcel` (retrato 2, segurando a caixa); durante a fala as poses seguem o retrato, e ao fechar ela volta à caixa. `TickNicoWaitingPose` (NicoPoses.cs) confere a cada 0,5 s, o que cobre o banco HD chegando depois e a troca de estilo; no Clássico nada muda (o banco não tem os clipes). `RetailTownResidentSpriteView` ganhou `CurrentClip`/`PlayingExplicitClip`. Compila; não testado em partida. Backups em `Validation/NicoBoxPose/Before`.
- **Bases de poses (`Tools/hd_frame_base.py poses|posecheck nico|selfi|patty`):** o kit da Nico virou genérico (`POSE_KITS`). Pivô e escala por quadro vêm do JSON HD (a Patty tem quadros recalibrados): o idle de referência aparece no tamanho do jogo, com uma linha de pés comum às três vistas.
  - Selfi (`selfy_equipped`, célula 288, folha 864×864): mão na cintura (retrato 1, frente/lado/costas), dedo nos lábios (3) e rindo com a mão na boca (4), mantendo chapéu e cajado do sprite de campo.
  - Patty (`paty`, célula 324, folha 972×972): mãos para trás (0, frente/lado/costas), mão na cintura (1–2, sem o regalo de pele) e mãos no rosto (3); só 17 px acima da cabeça, por isso mãos erguidas ficam ao lado da cabeça.
  - Retratos de maiô (Selfi 5, Patty 4) ficaram de fora (bancos de piscina separados). Saída em `ArtExperiments/HDBase/{selfi,patty}/new-poses/` (identidade, retratos, modelo com idle fantasma, `pose-plan.json`, `README-GPT.md`). O `posecheck` aceitou o próprio idle no modelo (7/7 em cada). O kit da Nico não foi regerado. Backup do script em `Validation/PoseKits/Before`. Nada instalado.

## 2026-12-10 — Poses da Nico com movimento; pai da Nico de lado sem "morph" (Claude)
- **Poses `pose_*` (um quadro cada) ganharam movimento** em `RetailTownResidentSpriteView.PresentPoseMotion`: respiração (estica na vertical a partir dos pés, largura compensada), balanço girando no plano do billboard em volta dos pés e, nas poses agitadas, um pulinho. Valores por pose (aceno balança mais rápido; caixa respira e quica de leve; brincalhona pula 0,035; emburrada respira curto; pensando/tímida balançam devagar). Fase pela posição do morador. O balanço só é aplicado no quadro em que a câmera reescreve a rotação (não acumula); escala volta a 1 quando o clipe termina; nada sentado ou nadando. Vale para qualquer banco com clipes `pose_*` (hoje a Nico). Adaptação do remake (a arte não tem quadros intermediários). Compila; não testado em partida. Backup em `Validation/NicoPoseMotion/Before`.
- **Pai da Nico (`nikotiti`, HD):** os quadros de lado foram gerados em ângulos diferentes (7/9/10/12 em três quartos, 11/13 de perfil, o 7 sem a tábua nas costas) e ele mudava de forma ao andar/parar. Nos clipes das direções de lado (0 e 2) do JSON Reimagined: 13 e 7 → 12, 10 e 11 → 9 (parado fixo no 9; caminhada 12,12,12,9,8,12,8,9). Pixels e Clássico intactos. `Validation/HdArtContract` passou (101 bancos). Backup em `Validation/NicoDadSide/Before`. Redesenhar o lado com ângulo único continua sendo a correção completa.
- **Revertido a pedido (mesmo dia):** o movimento das poses (`PresentPoseMotion`) saiu; `RetailTownResidentSpriteView.cs` voltou ao backup de `Validation/NicoPoseMotion/Before` (mantém `CurrentClip`/`PlayingExplicitClip`). As poses da Nico voltam a ser quadros parados. A correção do pai da Nico continua.

## 2026-12-10 — Bases de poses pelos retratos: Mia, Vivian, Cherrl, Fur, Weedy, Wreath (Claude)
- `Tools/hd_frame_base.py` ganhou 7 kits em `POSE_KITS` (gera com `poses <kit>`, confere com `posecheck <kit> <folha>`). Os kits podem ter mapa de direções (`dirs`, para o banco de 8 direções da Wreath: frente 2, lado 0, costas 6), quadros de referência próprios (`ref_frames`) e retrato por nome de arquivo (procura em Accepted e depois em `Validation/PortraitPngs`).
  - Mia (`mia`): mãos juntas no peito (0–1), mãos unidas sob o queixo (2–3), curvada com as mãos nos joelhos (4–5). Mantém os óculos; o livro fica de fora.
  - Vivian (`vivian`): mãos para trás (0–1, com costas), queixo nas mãos (VivianRetail 2), braços para cima dançando (VivianRetail 4; 60 px de folga acima da cabeça).
  - Cherrl xale (`cheril_window`): mão no rosto (1), abraçando o Chappy (0). Enfermeira (`cheril`): pano seguro no peito (7–8, com costas).
  - Fur (`far`): mãos juntas na frente (0, com costas), pirulito (1), mão na testa (2), mão no queixo (3), mãos no peito (4). Só o gesto: a roupa é a de campo (túnica laranja, legging escura, botas cinza), não o vestido dos retratos.
  - Weedy (`wedy`): mãos para trás inclinada (0, com costas), segurando o Livro dos Monstros (1). Referência = quadros 0/1/2 (de pé), porque o idle dela pula.
  - Wreath (`rees`): mãos juntas na frente (0, com costas), mão no peito (1, sem gravidez), triste de olhos fechados (2).
  - Fora: retratos de maiô, Wreath deitada e os que repetem a pose de espera.
- Saída em `ArtExperiments/HDBase/<kit>/new-poses/`. Descrições de identidade conferidas contra as faixas de identidade (Fur, Cherrl e enfermeira corrigidas para a roupa do sprite). `posecheck` com o próprio idle no modelo: 43/43 células. Backups do script em `Validation/PoseKits/Before`. Nada instalado.

## 2026-12-10 — Ferraria/bar: remapeamento indevido de UV
TownInteriorScene.GenericFurniture.cs selecionava pelo CLUT e remapeava todas as ilhas; metal ferraria s11 e pisos bar s9/33/38/42 foram comprimidos em um pixel pela Clamp01. Filtro limites origem/tamanho da ilha (tolerancia .01px) preserva essas ilhas e mantem madeira do mobiliario. Atlas inspecionados, nao vazios; sem alterar texturas/geometria/Classic. Backup Validation/InteriorTextureGaps/GenericFurniture.before.cs; audit.py/blacksmith-atlases.png. Editor/compile pendentes, CLI ausente; semPlay/build/saves.

## 2026-12-10 — Novas poses HD Weedy/Mia/Wreath/Vivian (Codex)

- Seguidas bases ArtExperiments/HDBase/<nome>/new-poses. Imagegen criou11poses/25vistas; folhas324px, Weedy972x648 e demais972x972, vistas nao pedidas vazias. Identidade HD de campo, gesto dos retratos; Wreath nao gravida. Posecheck oficial25/25; folhas finais inspecionadas. Weedy duas linhas receberam extracao alpha viaimagegen; clean-v1/v2 rejeitadas porhalo, fontes aceitas *-extracted.png.
- Tools/install_resident_new_poses_hd.py acrescenta clipes pose_* e quadros aos bancos wedy45->50, mia36->42, rees24->31, vivian39->46. Texturas streamed2592x2268/1944/1296/1944; manifest/info somente dimensoes destes bancos. Backups ArtExperiments/ResidentsNewPosesHD/Before. BlocosDXT5base antigos preservados; menoresmips regenerados. Pivos novos medidos alphaDXT5>=32/clearance.5pxHD; antigos preservados ou default antigo explicitado.
- Novo ResidentDialoguePoses.cs em StoryAsk, retratos Weedy0/1,MiyaRetail0..5,Wreath0..2/BrokenAmulet,Vivian0/1/Retail2/3/4; fecha/troca fala libera locomocao. SoRedesigned e apenasbancoscomclip. Wreath8direcoes diagonais mantemidle, semarteinventada.
- validation.json:144quadrosanteriores pixelidenticos,clipes/ticks/pivos/escalas anteriores preservados,cadeiasDXT5validas. Classic semmudancas. Indice504C#/379Python regenerado. Graphifyterminal indisponiveluvtrampoline; agentesmapeamento indisponiveisquota.
- Compilacao/Console e visualemcena pendentes: conector ofereceapenasstatus, CLIausente. SemPlay/build/saves. ProximoEditor: seisestadosdeconversa/apoio/cancelamento/volta caminhada/trocaestilo/streaming.

## 2026-12-10 — Poses novas nas falas: Mia, Weedy, Wreath, Vivian (Claude)
- As folhas e clipes `pose_*` desses quatro bancos (instalados pelo Codex, `Tools/install_resident_new_poses_hd.py`) já eram ligados aos retratos das falas de história por `TowerGameController.ResidentDialoguePoses.cs` (em `StoryAsk`/`StoryTalk`). Conferido: os nomes dos retratos usados pelo jogo (`MiaPortrait`/`MiyaRetail_variantN`, `VivianPortrait`, `WeedyPortrait`, `WreathPortrait` etc.) batem com o mapa; os 20 retratos mapeados apontam para clipes existentes nos bancos.
- Acrescentado: a conversa comum de morador (`ShowTownDialogue` com `_activeTownNpc`, retrato padrão do falante) também aplica a pose do retrato (`DefaultTalkPortrait`); as piscadas do livro da Weedy (`Weedy_variant1_frame1..3`) contam como a pose do livro; `TickResidentDialoguePose` devolve a moradora à caminhada/espera quando nenhuma janela de diálogo está aberta, por qualquer caminho que a conversa feche.
- **Patty:** ainda sem folha de poses (só a base em `ArtExperiments/HDBase/patty/new-poses`); nada a ligar.
- Compila sem erros; Console sem erros. Não testado em partida. Backups em `Validation/ResidentTalkPoses/Before`.

## 2026-12-10 — Koh parado: cidade × torre no original (Claude, só conferência)
- O original tem bancos separados do Koh: torre (DUNGEON, `Sprites/Characters/Koh/koh-retail-locomotion.png`) e cidade (`extracted_assets/reimagined_pipeline/TownSpriteBanks/town_koh`, 242 animações; parado = animações 15–19, uma por direção). A pose parada é idêntica nos dois: mesmo contorno pixel a pixel nas 5 direções, só variações de 2–15 nos tons da paleta.
- Nas duas, a mão esquerda da tela fica fechada/curvada e a direita aberta, com os dedos para baixo. A folha HD (`Reimagined/Tower/KohLocomotion.png`, coluna 0) segue isso. Não é efeito do equipamento: é o desenho original. Nenhuma base gerada (o pedido era gerar só se houvesse diferença). Nada alterado.


## 2026-12-10 — Guy HD refeito pela silhueta (Codex)
Pedido: refazer spritesheet usando ArtExperiments/HDBase/guy. Gerados 60 quadros com imagegen; revisão individual das falhas e de oito vizinhos para consistência. Instalador Tools/install_guy_silhouette_hd.py preserva IDs e todos os clipes/ticks/escalas, registra limites das poses originais e reprova IoU<.80. Sem snap para forçar contorno. Check oficial idle24/24 média.880;walk48/48 .871;action_0456/56 .872;60 únicos média.8694. Atlas gy streamed 2592² DXT5 fullmips gzip611524bytes, flipY correto;60pivos medidos noalpha comprimido comclearance.5px. Apenas gy HD blob/JSON alterados;Classic hashes idênticos e gy_kneel separado intacto. Fontes,Before,result,contact ewalkGIF em ArtExperiments/GuySilhouetteHD. Contato final inspecionado; animação noEditor,compilação/Console/GPU pendentes (tool somente status,CLI ausente). NenhumPlay/build/saves. CODE_INDEX atualizado;Graphify query falhou uvtrampoline. Próximo:previewisoladoGuy no prólogo,apoio/animação/trocaClassicHD.


## 2026-12-10 — Patty novas poses HD pelos retratos (Codex)
Criadas3poses7vistas conforme kit HDBase/patty/new-poses:maosatras3,cintura2,bochechas2. Imagegenporlinha,limpezaalpha cintura,imagegen;posecheck7/7 epreviewfundosolidoinspecionado. Instaladorcompartilhadoagoraaceitapatty eacrescenta7quadros36->43 no patyHD2592x1944,DXT5fullmips,manifest/info. Validacaooffline36quadrosoriginais pixelidenticos,clipes/ticks/pivos/escalaspreservados e mipchainPASS;Classicintacto. ResidentDialoguePoses.cs mapeiaPattyRetail0handsbehind,1/2handhip,3cheeks;defaulttalkPatty0;reset/ResumeLocomotion existente. Gestosremake,naoposesnativas;roupacamposemestoladoretrato. ArtExperiments/ResidentsNewPosesHD/Patty-README.md,Before,patty-result,validation,preview. Codigoapenasextensao switch/choice,semrefatoracao;CODE_INDEXregenerado. Graphifyqueryuvtrampolinefalhou. Nao compilado/Console/Editorvisual:toolapenasstatus,CLIausente. SemPlay/build/saves. Proximo:previewisolado conversas/apoio/streaming/trocaestilo/retornoandar.


## 2026-12-10 — Nico novas poses: cabelo no tom da folha antiga (Codex)
Corrigidas7linhas14vistas viaimagegen usando cabelo idleHDantigo como referência ampliada;primeirapassagemescura/cinza rejeitada,finalcomparado ladoalado. FontesrawNicoNewPosesHD atualizadas e banco nikoHDstreamed reinstalado;62frames2304²,posecheck14/14. ValidaçãoHairTone/result confirma48quadrosoriginais/mips0..4 byteidenticos,metadadosatuaisclipes/ticks/escalaspreservados,somente novos pivôsremedidos;Classic/manifest hashesidenticos,mipchainPASS. HairTone/Before backup banco/fontes;comparison.png inspecionado. NãoémapaRGBdeterminístico;ediçãovisualdasfontes. NenhumC#alterado;Editor/Consolependentes ferramentaapenasstatus/CLIausente;semPlay/build/saves. Graphifyqueryfalhouuvtrampoline. Proximo:previewidle->poses ecaixanapraca.

## 2026-12-10 — Poses da Patty ligadas; Koh parado HD com as mãos iguais (Claude)
- **Patty:** os clipes `pose_hands_behind`/`pose_hand_hip`/`pose_cheeks` (folha instalada por outra sessão, `ArtExperiments/ResidentsNewPosesHD/patty-*`) ligados aos retratos em `ResidentDialoguePoses.cs`: `PattyRetail_variant0` (e `Patty_variant0`) mãos para trás, 1–2 mão na cintura, 3 mãos no rosto; conversa comum = retrato 0. Havia entradas duplicadas da Patty (as duas sessões adicionaram ao mesmo tempo, gerando CS8510); ficou uma só. Compila.
- **Koh parado (Redesigned):** a pose parada HD de frente (linha 0, coluna 0) tinha a mão da esquerda da tela fechada e a outra aberta; de costas (linha 4), o inverso (fiel ao original, ver a seção anterior). A pedido, a luva aberta foi espelhada sobre a fechada nas duas células (eixo = bordas externas das duas luvas; a luva antiga e o contorno dela foram apagados antes, preservando calça e bolsa). 532 pixels mudaram, só nessas duas células; diagonais/lados intactos (uma mão escondida ou de perfil). Clássico não muda. Script em `Validation/KohEqualHands/mirror_hands.py`, backup da folha em `Validation/KohEqualHands/Before`. Reimportada no Editor (3264×1536). Se a folha for remontada por `Tools/stabilize_koh_gait_hd.py`/builders, reaplicar o script. Não visto em partida.


## 2026-12-10 — Patty mancando: escala/pivô da caminhada (Codex)
MedidoatlaspatyDXT5atual43frames:walkaltura214..225lateral/217..226frente/193..204costas,apoio0..5px,eixotroncoate9pxlateral. Tolerancia5%restauradoranterior deixavavariacao. NovoTools/fix_patty_walk_alignment.py calibra27frameswalk/idle porreferenciaidledecadadirecao:alturaunificada,eixofaixatronco48..64%alinhado,pivobottomupmedidoalpha32comclearance.5px. SomenteHDJSONframeScales/framePivots;blobhashidêntico,Classic/clipes/ticks/7novasposes eoutros9frames preservados. Offlinealturaestavel/apoio/idempotenciaPASS;walkaftercontactinspecionado;ArtExperiments/PattyWalkAlignment result/backup/GIF/PNG. Reaplicaraposrebuildpaty;naorodarrestoreantigoqueapaganovasposes. NenhumC#alterado;indice504C#/381Python. Graphifyfalhouuvtrampoline;Editor/Consolependentes(toolapenasstatus,CLIausente). SemPlay/build/saves. Proximo:previewisoladoviewreal4direcoes/transicoesidlewalk/dialogos.

## 2026-12-10 — Atlas da ponte
TownBridgeUv.cs remapeia somente as pontes da captura Monsbaiya: page7clut29634/30019 (arcos) e29633 (bordas), mais margens page137clut28800/28872 nos limites dos tres vaos. Regioes limpas de alvenaria do mesmo atlas substituem telhas/ornamentos/partes de props. Hook RetailTown antes TownExteriorArtView. Classic restaura UV nativos; vertices, triangulos, colisoes e blobs nao mudam. Auditoria OBJ offline:212 triangulos selecionados,54946 intocados; arcos56+16,bordas8,margens132. ArtExperiments/BridgeAtlasFix atlas decodificados/result.json/Before. CODE_INDEX atualizado. Graphify query falhou uv trampoline; CLI Unity ausente e plugin sem servidor acessivel, portanto compilacao/Console/captura visual pendentes; nao houve Play/build/saves. Proximo: preview isolado das tres pontes nos dois estilos, incluindo troca async de textura.

## 2026-12-10 — Cerca do bar somente madeira
CarpenterFenceUv.cs estende o recorte HD de madeira existente (x36..59,v195..220) para a cerca frontal do bar, centro X92.9..103.1/Z80.9..82.1/Y0..1.45. Identidade confirmada por Doors/placements.json: Interior_20_bar em98,80 e OBJcapturado. Tres materiais page8clut29769/29771/29772. Auditoria OBJ:76triangulos novos (40/24/12);200triangulos carpintaria preservados. Sem alterar blobs/geometria/colisao;Classic restauraUVoriginal. Backup/result ArtExperiments/BarFenceWood. Diff-check PASS; CODE_INDEX regenerado. Graphify falhou uv trampoline. CLIausente; conector responde conectado mas ferramentas de compilacao/Console/captura nao expostas, portanto validacaoEditor pendente. Proximo:previewisolado barClassic/HD e compilarConsole,semPlay/build/saves.

## 2026-12-10 — Apoio dos tres residentes dos caca-niqueis
SetupCasinoResidents identifica SlotAttendant(coelha),CasinoWoman,CasinoOldMan. Fora do fix anterior da roleta. AlphaDXT5 >=32 medido em57quadros(15+21+21):pivos antigos enterravam9.5..23pxHD. JSONsHD framePivots recalibrados clearance.5px;X/pixels/clipes/ticks/escalas/Classic preservados. Aliasestextuais desses3 removidos se presentes para respeitar metadados proprios. ArtExperiments/CasinoSlotsGrounding Before/result.json; verificacao57apoios e paridade demais camposPASS,diffcheckPASS. SemC#edit/build/Play/saves. ValidacaoEditor/Console/captura pendente:CLIausente/conectorapenasstatus. Proximo:previewisolado15+21+21poses sobrepiso/trocaestilo e conferir na sala slots.

## 2026-12-10 — Selfi novas poses HD
Kit handoff seguido:3poses7vistas viaimagegen;folha864x864 eposecheck7/7. Instalador compartilhado ganhou selfi;selfy_equipped48->55,2304x2016;48anteriorespixelidenticos,clipes/ticks/pivos/escalas preservados,mipchainPASS. ResidentDialoguePoses SelfiRetail/Selfi0/1mao cintura,2/3coy,4risada;fala padraoSelfi e resetexistente. ArtExperiments/ResidentsNewPosesHD Selfi-README/raw/selfi-poses/result/validation/Before. Classicinalterado. Indice atualizado;Graphifyqueryfalhouuvtrampoline. Compilacao/Console/preview naoexecutados:CLIausente,ferramentasUnityapenasstatus apesarrespostaconectado. SemPlay/build/saves. Proximo:compilar epreviewisolado dialogos/apoio/trocaestilo.

## 2026-12-10 — Selfi poses tambem nos encontros da torre
Cidade ja coberta por StoryAsk/DefaultTalkPortrait. ShowVisitorLine EventFloor agora aplica pose em _towerEventSelfi pelo retrato atual;reset antes de cada linha,antesDepart eResetVisitorEvent impede pose travada durante saida/troca de falante. Retrato5piscina semnova pose mantemidle. ArtExperiments/ResidentsNewPosesHD/SceneIntegration Before/result;checksestaticos/clipes/diffPASS;EditorcompilacaoConsole naoacessivel (apenasstatus). SemPlay/build/saves.

## 2026-12-10 — Perfil mobile e texto mínimo de 14 px (Claude)
- **Arte HD em celulares (`DxtSoftwareDecoder.cs`):** os blobs de streaming são DXT1/DXT5, que a GPU de quase todo celular no navegador não lê; antes `StreamedTextures` desligava o streaming e o Redesigned caía no Clássico. Agora, sem suporte a DXT, o blob é decodificado por software para RGBA32 com a mesma cadeia de mips, tamanho e orientação; o orçamento conta o tamanho real (4× DXT5, 8× DXT1). PC continua enviando DXT direto.
- **`MobileProfile.Active`** (cache de `RuntimeDeviceProfile.IsMobile`): render scale no máximo 2× a grade baixa e nunca acima da tela (era até 8×/2160 linhas; no modo Nativa 1× em vez de 2×), fractal da torre pré-calculado na metade, sem desfoque de diálogo, 30 fps, orçamento de texturas 256 MB, tela sem apagar (`Screen.sleepTimeout` no nativo; Wake Lock pelo `MobileDevice.jslib` no navegador, pedido de novo a cada toque/volta da aba). A oclusão ambiente já era desligada no WebGL/mobile.
- **Salvar em segundo plano (`TowerGameController.MobileLifecycle.cs`):** `SaveForBackground` grava o progresso da cidade (`PersistTownProgress` + `PlayerPrefs.Save`) ao perder o foco, em `OnApplicationPause` e quando a aba fica oculta/é fechada (`visibilitychange`/`pagehide` no jslib chamam por `SendMessage`). Não salva na torre, no título/prólogo, na volta final nem durante troca de sala; no máximo uma vez por segundo.
- **Texto mínimo 14 px** (layout virtual 640×480): `MinTextSize` (InventoryLayout.cs). Estilos de 12–13 subiram para 14 (mensagens/log, saves, livro da Weedy, loja de monstros, HP do HUD, aviso de pular); os ajustes automáticos (`InventoryFittedStyle`, `DrawInventoryParagraph`, `ShopWrapStyle`) não encolhem abaixo de 14 e o `CrispFittedStyle` não encolhe abaixo de 14 × escala. Onde o texto não couber ele é cortado em vez de encolher.
- **Conflito com outra sessão:** a instalação das poses da Selfi passava o `TowerEventNpc` para `ApplyResidentDialoguePose(NPCController…)` e travava a compilação; o parâmetro virou `Component` (o método só usa `GetComponent`).
- Compila sem erros. `Validation/MobileProfile/Decoder.cs` (compara decodificação por software com a da GPU em blobs reais DXT5/DXT1) preparado; ver resultado no HANDOFF. Backups em `Validation/MobileProfile/Before` e `Validation/MinFont14/Before`. Não testado em celular.

## 2026-12-10 — Wreath fala do Isaac uma vez só (Claude)
- No original (`select_next_dialogue_line`, porte em `TownHomeDialogueSelector`), depois do 5º andar a Wreath dá o aviso do Isaac (0x80017152, liga a flag 158) e, em todo dia novo até o Koh falar com o Isaac (flag 5214), repete o lembrete 0x800172A3. A pedido do dono, ela fala só uma vez: em `WreathStory` (HomeResidents.cs) a flag 5214 conta como ligada quando a 158 já está, e o seletor segue para os outros assuntos dela. O porte do seletor não mudou. `Validation/WreathIsaacOnce/Validate.cs` passou (3 dias × 2 conversas: uma única fala do Isaac). Backup em `Validation/WreathIsaacOnce/Before`.

## 2026-12-10 — Mia presilha nas poses HD antigas
36quadros locomocao/acoes receberam presilha laranja igual6novasposes. Imagegenemgradecabecas,extracaoapenasaderecos gerados;blocosDXT5mip0 naoafetados copiados byteexatos. mia.dxt5z unico runtime alterado;JSON/clipes/ticks/pivos/escalas/Classic intactos. Novas6posesmip0inalteradas; mipssuperiores reconstruidos. ArtExperiments/MiaHairClip Before/generated/after/preview/result/README,promptregistrado;previewinspecionado. SemEditor/Console/GPU:CLIausente,toolsapenasstatus;semPlay/build/saves. Proximo:conferiranimacao/trocadeposes noEditor. Reaplicaraposrebuildmia.

## 2026-12-10 — Fur e Cherrl novas poses HD
Oito poses18vistas imagegen conforme3kitshandoff: Fur5/11,Cherrlxale2/4,enfermeira1/3. Posecheck18/18,folhasinspecionadas. far30->41,cheril_window21->25,cheril39->42;90quadrosanteriorespixelidenticos,clipes/ticks/pivos/escalas preservados,mipsPASS. Installercompartilhado suporta3kits;ResidentDialoguePoses vincula Fur0..4 eCherrl0/1/7/8,FalaDefault/Resetexistente;semforcarroupaestagio. ArtExperiments/ResidentsNewPosesHD Fur-Cherrl-README/raw/folhas/results/Before/fur-cherrl-validation.json. Classicintacto;Graphifyqueryfalhouuvtrampoline,indiceatualizado. EditorcompilacaoConsole/captura naoexecutados:conectorso status/CLIausente. SemPlay/build/saves. Proximo:previewisolado dialogos3bancos/trocaestilo/apoio,checarfontesassincronas.

## 2026-12-10 — Fur/Cherrl poses nas cenas
Auditoria: FurTalk/FurAsk eCherrlTalk/Ask ja usamStoryAsk->ApplyResidentDialoguePose. Lacuna real:Cherrlantesenfermeira geralmenteusa cheril_bed (RetailResidentBanks.Apply);poses existiam apenascheril_window. Anexadas4mesmasvistas aoHDcheril_bed21->25,semalterarroupa/flags/movimento/pixelsClassic.4bancosagoracobertos;21quadrosbedpixelidenticos eclipes/pivospreservadosPASS. ArtExperiments/ResidentsNewPosesHD fur-cherrl-scene-validation.json,cherrl_bed-result,Before eREADMEcomreproducao. EditorcompilacaoConsole/previewpendentes:toolsso status/CLIausente. SemPlay/build/saves.


### 2026-12-10 — SlotAttendant idle sem sanfona (Codex)
A compensacao 0.93 anterior nao eliminou a diferenca de proporcoes entre desenhos. Idle HD agora segura o mesmo quadro de stand em cada direcao (7/2/7/12), loop48ticks, sem alternar corpo/cabeca. Apenas clip idle do JSON alterado; caminhada/outros clipes, pivos, escalas, arte e Classic intactos. Backup e verificacao estrutural em ArtExperiments/SlotAttendantStableIdle. Offline PASS; nao validado visualmente no Editor/Console (CLI ausente/ferramentas nao expostas), sem Play/build/saves. Proximo: preview isolado idle nas quatro direcoes.


### 2026-12-10 — Alpha residual dos atores (Codex)
Screenshot Vivian deixa linha do tablado aparecer. Medicao DXT5: alpha nao-zero percentis10/25/50/75=214/251/253/253; corpo nao totalmente opaco. ActorSpriteDepth.shader normaliza alpha>=.95 antes tint/fade; sharp premultiplicado divide RGB pelo alpha antes de torna-lo1. Ambos subshaders; bordas suaves, fades, depth/geometry e blobs preservados. ArtExperiments/ActorOpacityFix Before/README. Checks estaticos e matematica de blend; GPU/Console nao disponiveis, nao afirmar oclusao geometrica totalmente corrigida. Proximo:previewisolado Vivian/tablado e fades, semPlay/build/saves.


### 2026-12-10 — Oclusao Vivian: profundidade final dos atores (Codex)
Dono confirmou que normalizar alpha nao resolveu. Causa adicional confirmada em codigo: ActorSpriteDepth ZWriteOff excluia atores da profundidade; AzurePostProcessFeature aplicava AO/DOF/fog apos transparentes com profundidade apenas opaca, permitindo linhas do cenario nos corpos. Agora ZWriteOn com clipalpha.01 nos3retornos fragment, sem recorte no helper; posprocessamento usa attachment final ativa semMSAA via bindingprivado _AzureSceneDepth, shaderEyeDepth le essa textura. CopiaURP0 inalterada para agua. URP atualMSAA1;fallbackfuturoMSAA usaopaque eprecisararesolve. Validacaoestatica7checksPASS/diffcheck;Editor/GPU/Console pendentes, conexao soexpostatus/CLIausente. ArtExperiments/ActorDepthPostFix backups/result/README. Solicitei reconexao eEditorforaPlay; nao afirmar falha visual resolvida. Proximo:compilar,previewVivian/tablado/fades/atores/agua. Graphifyconsultaonline+2agentesread-only,CLIuvtrampolinefalha;semclasseimportantenova,indiceatualizado.


### 2026-12-10 — Regressao ZWrite escudo/AuraBike (Codex)
Usuario reportou flicker aposajusteoclusao. KohSpriteView equipamentos sortingOrderbody+/-1, ActorSpriteDepth compartilhamplano; bike separado masmesmoXZ do rider. GlobalZWriteOn disputa profundidade dessaspartes. Shader ganha _ActorZWrite(default1) nos2subshaders; AwakeActorDepth classificaKoh/bike, conversaooriginalmaterialusa cacheMaterials ouLayeredMaterials, setando0no segundo. Mantem composiçãoantiga deKoh/escudo/bike, NPC/monstros1 eposdepthanterior. SemnovoGetComponentemloop, nemnovaalocacao porframe;caches2limpos. ArtExperiments/ActorLayeredDepthFix backup6staticchecksPASS/result/README. Precisa recriaratores/parareclassificarmateriaisjaexistentes. Compilacao/Console/GPU naoexecutados ferramentasUnitysostatus/CLIausente. Proximo:previewisoladoescudo8direcoes/ataque,bikeparada/movendo,Vivian/tablado/fades. SemPlay/build/saves;CODE_INDEXregenerado,GraphifyCLIuvtrampolinefalhou/connectorconsultado eexplorerread-only.

Atualizacao: classificacao em OnEnable cobre reload; materiais ja ActorSpriteDepth tambem recebem variante ZWrite0 preservando ColorKey. Nao exige reiniciar para fontes ja convertidas se OnEnable foi executado; preview continua pendente.

## 2026-12-10 — Mobile (2ª rodada): nomes, tela cheia, texto maior, pausa, vibração, partículas, escolha de estilo (Claude)
- **Nomes no celular (`TowerGameController.MobileTextInput.cs` + `Plugins/WebGL/MobileTextInput.jslib`):** no navegador do celular o campo de texto do IMGUI não abre o teclado. `NameField` desenha a caixa (com cursor piscando) e, ao tocar, abre o `window.prompt` do navegador. Usado no nome do Koh (prólogo), do Kewne e no apelido do familiar. Fora do celular no navegador continua o `GUI.TextField`.
- **Download:** no celular `StreamedTextures.TryPrefetchInBackground` não baixa nada de forma especulativa; a arte é baixada quando a sala/área precisa (o `Prefetch` da sala de destino continua).
- **Tela cheia/orientação (template `AzureDreamsPWA`):** manifesto com `"orientation": "landscape"`; no celular o primeiro toque entra em tela cheia e trava em paisagem onde o navegador deixa (Android); em retrato aparece "Rotate your device / Gire o aparelho". Backup em `Validation/MobileRound2/Before/WebGLTemplate`.
- **Texto maior no celular:** `_bodyStyle` 15→17 e `_messageStyle` 14→16 só com `MobileProfile.Active`; os ajustes automáticos reduzem onde não couber (mínimo 14). A escala geral da interface não mudou (a tela virtual tem altura fixa de 480 e os painéis contam com isso).
- **Pausa em segundo plano:** a música da área (`AzureBgm.jslib`) para quando a aba fica oculta e volta ao reaparecer, a menos que o jogo a tenha pausado; no celular `AudioListener.pause` acompanha foco/pausa.
- **Vibração (`Haptics.cs`, `Azure_Vibrate`):** dano no Koh (30 ms, 60 ms se ≥25% do HP), crítico (45), Koh subindo de nível (80), toque nos botões virtuais (12). Só no celular; o Safari do iOS não tem a API.
- **Conversão de textura em partes:** `DxtSoftwareDecoder.Job` decodifica fileiras de blocos até 6 ms por quadro (`StreamedTextures.StepSoftDecode`); a textura só é registrada e avisada (`Ready`) ao terminar. `Validation/MobileProfile/Decoder.cs` passou: igual à decodificação da GPU (média ≤0,33/255) em DXT5 2880×1728 (~140 ms no Editor em 23 partes) e DXT1 1024².
- **Perfil celular:** sem sombras de nuvens e sem refração da água (espuma e ondulação ficam).
- **Opção "Partículas" (Efeitos gráficos, `TowerGameController.ParticlesSetting.cs`, `ad_settings_particles`):** padrão ligada no PC e desligada no celular. Desliga poeira/feixes dos interiores, névoa e poeira da torre, vapor (banho/prato), ondas ao nadar, rastros e explosões de magia (com o clarão de luz e o tremor do impacto), faíscas de golpe e poeira da moto. Os FX originais, números de dano e o flash do golpe continuam.
- **Primeira execução (`TowerGameController.StyleChoice.cs`):** sem estilo salvo (`ad_asset_mode`), antes do vídeo da Konami aparece a escolha Redesigned × Clássico (setas/roda, confirmar, clique ou toque); depois seguem os vídeos. O rótulo do estilo novo passou de "Reimagined" para "Redesigned"/"Redesenhado" (também nas Configurações). O idioma padrão já era inglês (`GameLanguage`).
- Compila sem erros; MobileTaps, MobileVisibility e MenuWheel passaram. Backups em `Validation/MobileRound2/Before`. Não testado em celular nem em partida.


### 2026-12-10 — Selfi civil: proporcoes e separacao da torre (Codex)
Usuario pediu folha antiga com proporcoesnovas e explicitou cidade semhat/staff, torre equipada. Imagegen6batches3x2refaz33quadroscivil selfy usando anatomianova, depois7posesdialogo civis hand_hip/coy/giggle. Mantem bobazul/tunicaro xadourada/col verde/luvas/botas. Technicalpack registraalturaporvista215/212/214, cabecacentrada eapoio, encodaDXT5mipsbottomup. Runtime selfy33->40,2592x1620mesmodimensionamento/manifest;clipes/ticks33preservados,40pivosalphaDXT5>=32 clearance.5,novoJSONcom3clips. selfy_equipped55quadrosNAOalterado. RetailResidentBanks selfi->selfy (cidade/interiores,ambosestilos); SpawnVisitor torre reaplica selfy_equipped explicitamenteantesTowerEventNpc para manterhat/staff emtodosvisitantes;pool_selfyintacto. ArtExperiments/SelfiProportions README,promptset,generated0..5,cityposes,pack.py,Before,result7checksPASS epreviewcinza40inspecionado. ArteClassicinalterada;selecaoClassiccidadeagoracivil porpedido. Editor/GPU/compileConsolependentes;toolUnityso status/CLIausente. NaoPlay/build/saves. AgentesGraphExplorer/Yaml somenteleitura confirmaramrotas/prefab. CODE_INDEXregenerado;GraphifyCLIuvtrampolinefalhou/conectorconsultado. Instaladoresantigos sobrescrevemesta revisao.


### 2026-12-10 — Selfi humana e cidade estatica (Codex)
Corrige errogeracaoanterior: prompts haviam pedidoelfears semautorizacao; dono reportou e pediu cidadeparada. Imagegen3vistasativas humanas pequenasarredondadas (2frente7lado12costas),preservando outfit/proporcoes. selfy.dxt5z troca3cels,37outrosmip0byteidenticos;DXT5pivos3recalculados. TODOSclipes JSONcivilClassic/HD agora frameunicopordirecao7/2/7/12,60ticksloop, incluindo pose_dialogo/walk; nuncaoscila/trocaposena cidade. Rotacao direcional/interacoesmantidas. Torre selfy_equipped epoolintocados. ArtExperiments/SelfiHumanEars README/prompt/Before/generated/atlas/preview/result; previewcinza3inspecionado. SemC#runtimeedit,Play/build/saves. Editor/Console/GPU pendentes toolsstatusapenas. Instaladoresanteriores sobrescrevem, reaplicarcorrecao.

## 2026-12-10 — Selfi equipada proporcional às poses novas
Refeitos por imagegen os48quadrosHD antigos de selfy_equipped (36desenhos distintos,12duplicados reutilizados), mantendo chapéu/cajado, orelhas humanas arredondadas e animações da torre. Registro170px/apoio264 e pivos medidos apósDXT5 com0.5px de folga. Sete novasposes48..54 preservadas pixelidenticas e blocosmips0..3 identicos; clipes/ticks/Classic/cidade/piscina intactos. Instalados selfy_equipped.dxt5z e JSON HD. Fontes/backups/pack.py/result/preview em ArtExperiments/SelfiEquippedProportions; preview inspecionada e offlinePASS. Editor/Console/animaçãoGPU pendentes: Unity sóstatus exposto, sem eval/recompile; semPlay/build/saves. Rebuild pelo instaladorantigo sobrescreve: reaplicarpack.

## 2026-12-10 — Cidade espelhada corrigida pela câmera (Claude)
- **Confirmado:** a captura da cidade (`Monsbaiya.obj`) é a imagem espelhada do original. Com a câmera de jogo (yaw 180, pitch 35) o remake mostra o porquinho à esquerda do restaurante; o original (`community/4.mp4` ~347 s) à direita, com a cerca do bar atrás. Espelhando o render do remake, a cena bate (`Validation/TownMirror/compare.png`, `compare2.png`). A transformação de `BuildTownMap` (X invertido pelo importador + escala Z −64) é uma rotação, então o espelho vem dos dados da captura.
- **Correção (`TowerGameController.TownMirror.cs`):** só a imagem é espelhada, na cidade aberta (`_area == Town && !_interior && UsingRetailTown`): `ApplyTownMirror` (no `LateUpdate`, depois de `UpdateCameraFollow`) refaz a projeção a cada quadro e inverte o X; enquanto essa câmera renderiza, `GL.invertCulling` fica ligado (callbacks do `RenderPipelineManager`). Coordenadas, portas, moradores, colisões, alturas e saves não mudam. Tudo que usa a matriz da câmera acompanha (WorldToScreenPoint, ScreenPointToRay, brilho dos raros, números flutuantes).
- **Controles:** `CameraRelativeMovement` inverte o X do direcional e `ReadCameraControls` inverte os giros de 45° (teclas e deslize no celular), para "direita" continuar indo para a direita da tela. O deslize que vira o Koh usa a mesma conversão.
- **Efeito colateral aceito:** os sprites são espelhados junto com a imagem. Isso mantém o movimento coerente (sprite de lado acompanha a direção na tela); só as poses de frente/costas aparecem com os lados trocados (ex.: mão aberta/fechada do Koh). Interiores, torre e minigames não mudam. Os interiores não foram comparados com o original.
- Validação fora do Play: `Validation/TownMirror/CullQuad.cs` (plano de face única com `TownNaturalSurface` e URP Unlit: some no espelho sem a inversão, volta com ela, 3364 px nos dois), `Validate.cs` (9: projeção só na cidade aberta, restaurada nos interiores/torre, segue a FOV, direcional invertido, liberação). Comparação final em `compare-final.png`. Backups em `Validation/TownMirror/Before`. Não testado em partida.

## 2026-12-10 — Alvenaria contínua nas pontes da cidade (Codex)
- TownBridgeUv agora identifica apenas triângulos candidatos de alvenaria por material, ilha UV e limites capturados das três pontes. Duplica os vértices selecionados, cria um submesh HD separado e usa projeção em coordenadas de mundo sobre BridgeMasonry.png, um tile repetível 256x256 derivado de page_11_clut_28682-hd.png. Isso impede vazamento de UV para faces vizinhas e remove o mosaico de atlas das faces de pedra.
- No modo Classic, os índices originais, UVs e materiais são restaurados. Não muda posições da malha, colisores ou demais materiais. Auditoria da pequena ponte: 128 triângulos de alvenaria isolados (68 page11, 60 page137); tile: 0 diferenças nas 512 amostras de borda. Backup e evidência: ArtExperiments/BridgeAtlasFix/Before/TownBridgeUv.cs e implementation.json.
- Unity recompile compilou sem erros; não foi feita prévia visual no Editor nem teste em Play Mode.

## 2026-12-10 — Auto-picking
Settings: Auto-picking padrão ligado, PlayerPrefs ad_settings_auto_picking. SetAutoPicking persiste;
CheckGroundItemOnArrival retorna antes de consultar/item/coletar/inspecionar quando desligado.
CompleteTowerCell também respeita a opção nos2coletoreslegados salvage/conversãoouro. Coleta manual,
armadilhas e elevador preservados. UI teclado/controle/click/touch row8,fecharrow10.
Validation/AutoPicking Before/Validate.cs/result.json:17checks Editorparado PASS e PlayerPrefs unchanged;
bluecollar e putbag mutáveis verificados porfonte para não gravar saves.

## 2026-12-10 — Botões na tela
Settings row9: preferência ad_settings_on_screen_buttons; padrãoWebGL/mobile/previewEditor ligado,
desktopruntime desligado. Override salvo prevalece; sem preferência, alternânciaGame/Simulator
segue perfil do dispositivo. MobileControlsWanted exige preferência; aoocultar solta toques viaSetVisible.
Emmobile mantém infraestrutura de GUI/gestos para não quebrar menus com botões ocultos;
desktop pode criar/remover overlay ao alternar. Validation/AutoPicking inclui propriedades/defaults/gates.
Backups Validation/OnScreenButtons/Before; semPlay/build/saves.

## 2026-12-10 — Cores HP na torre
DrawRetailTowerHud calcula verdeHP>=MaxHP,vermelhoHP*5<=MaxHP (long para limite exato),amarelointermediário.
DrawTowerHpFill comum para HUDcomatlas e fallback; borda preservada, preenchimento sólido com brilho/sombra.
Validation/TowerHpColors Before/result.json:9casoslimite offline PASS; runtime compilou viaUnityMCP.
Sem nova arte necessária, nem alteração de HP/regras de dano.

## 2026-12-10 — Moradores HD nítidos e alinhados
ArtExperiments/ResidentClarity README/prepare/pack/align/audit/backups/resultados:13artesdistintas,
303quadros,odori2..4reusam99=16bancos/402quadros. Melhoradetempotexturasharpnessnos13+contatosinspecionados.
95bancos/1803quadrosidlewalk4/8direcoes comalturaconstante/eixotronco/apoio.5pxHD;
quadros especiais negativos sópivoY;9pivosresiduaismúsico/gato;âncorasdeitado/ajoelhado preservadas.
JSONpool_narder separado doaliasnarder para não quebrar maiô. Pixel/clips/ticks/Classic/manifest preservados,
Mia6/Cherrl6/Cherrl_window4posesnovasmip0intactos. Repetiralignébyteidêntico.
PréviaEditor/dados finais registrada noHANDOFF; semjogar/build/saves.

## 2026-12-10 — Selfi civil gesticula como retrato
Osclipes pose_*selfy estavam fixadosna pose neutra porpedidoanterior "sem animação";
restaurados7gestos33..39,apenasHD; idlewalkcontinuamfixos7/2/7/12. Novaediçãoimagegen cobreorelhascomcabelo,
semchapéu/cajado. RoteamentoResidentDialoguePoses0/1cintura2/3coy4giggle jáexistia.
33anterioresmip0identicos;apoio.5px/eixotronco calibrados;Classic/torre/piscinaintactos.
ArtExperiments/SelfiCityDialogue README/Before/target/generated/pack/result/installed-preview.

- 2026-12-10 — Conferência final de streaming: WebStreamedTextureDeduplication.Deduplicate calcula hashes dos blobs fonte atuais e recopia o canônico antes de Brotli/delta no pós-build. As novas folhas não dependem de um alias antigo. Auditoria final ResidentClarity:100bancos/2360quadros, único apoio negativo é âncora deitada intencional cheril_recovery(-0.5px), excluída da calibração de pés. Nenhuma build gerada.

- 2026-12-10 — Validação final Selfi/Mia: componentes reais Configure em GameObjects inativos, texturas DXT5 explícitas;40/42sprites, pivôs ePPU conferidos;3clipsSelfi e3Mia aceitos. Todos objetos/texturas destruídos;semPlay/preferências alteradas. Evidência ArtExperiments/ResidentClarity/editor-component-result.json. Selfi cidade segue retratos0/1cintura2/3queixo4risada, continua estática fora do diálogo.

## 2026-12-10 — Log compacto mobile e andar abaixo da vida (Codex)
Somente RuntimeDeviceProfile mobile/previewEditor: log separado de diálogos, largura40% da largura anterior(0.87*0.4tela), fundo10%opacidade, semmoldura/barra lateral, últimaslinhasquebradasajustadasaoespaço. Safearea econtrolesintersectandoacolunaesquerda limitamaltura;botõesdireitosnãoencolhemolog. Andarmovidoabaixodomedidordevida,desktopinalterado. Controller.cs, RetailArt.cs, MobileControlsOverlay.cs;backupValidation/MobileCompactLog/Before. Graphify queryfalhouuvtrampoline;CODE_INDEXatualizado. ValidaçãoEditorpendente.

## 2026-12-10 — Log do celular: uma linha a mais e 10% mais largo (Claude)
- `CompactMobileLogBounds`/`DrawCompactMobileLog` (TowerGameController.cs): o topo do log compacto do celular sobe uma altura de linha (torre 116 → 116 − linha, cidade 58 → 58 − linha, sem passar da área segura), cabe uma linha a mais (até 5 em vez de 4) e a largura passou de 40% para 44% da janela (10% maior). O PC não muda. Backup em `Validation/MobileLog/Before`. Compila; não visto em aparelho (conferir se o topo não encosta no HUD da torre).

## 2026-12-10 — Moradores ao redor do lago antes da fonte (Codex)
SpawnFountainTownspeople antes retornava se StoryBuilding(fountain)false. Agora sete moradores existentes aparecem também antes da construção, mantendo IDs, bancos Classic/HD, posições, falas e patrulha circular das duas crianças. Vendedor center_pop/barraca continua exigindo fonte pronta, preservando progressão comercial;guardinterior eFindStoryActor evitamspawneminteriores/duplicatas. Pedido do dono, sem alegação de condição nativa original. BackupValidation/LakeResidents/Before. Editorpendente.

Validação final dos dois itens acima: Unity recompile up_to_date, Editor fora de Play e Console atual0erros0avisos. gitdiffcheck limpo. Não foram geradas builds nem executadas partidas; conferência visual em celular e spawn completo no mapa não realizados. Evidências Validation/MobileCompactLog/result.json eValidation/LakeResidents/result.json.

## 2026-12-10 — Beldo humano HD no andar40 (Codex)
Causa: UseRetailBeldo descartava HD e RefreshReimaginedPresentation retornava sempre que o bancoBoss estava ativo. Agora mantém/carrega Monsters/HD/Beldo, pré-carrega antes do andar e apresenta HD apenasnaformahumana;8direções,animaçõesnormais e trocaestilo. Specialforms fusion/KewneArm/Sword preservambancoautorado;downloadingtardionãosubstituiespecial. BeldoStandhumanoevitaflashclássico. SharedHd verificaprimeiroSpritevivoantesdereusarcache,poisexitPlaydeixavaSpritesdestruídoscomatlasvivo. 3scripts:MonsterTurnSpriteView.Beldo/Reimagined,TowerGameController.BeldoPrewarm. Validation/BeldoFloor40HD Before/Validate/result. Fixture real EditorPASS8direçõeshumano+2formasespeciais8direções+Classic+roundtrip;compilePASSConsole0erros0avisos. SemPlay/build/saves;GOinativo destruído eArtStylecachememóriarestaurado. AarteHDcombraço/espadanãoestáconcluída,nãoalegarHDintegral da luta;permanece ArtExperiments/BeldoArmHD/README.md(233poses).

## 2026-12-10 — Minimapa logo abaixo do marcador de ouro (Claude)
- `MinimapPanelRect` (TowerGameController.MiniMap.cs): o minimapa recolhido passou do meio da altura da tela (53%) para logo abaixo da plaquinha de ouro da torre (y 15–50 no layout 640×480, `DrawRetailTowerHud`): 8 px virtuais abaixo dela mais a moldura de 5 px. `DrawMinimap` agora usa o mesmo retângulo (antes repetia a conta), então o desenho e o toque/clique no minimapa sempre coincidem. Mapa aberto (cheio) continua centralizado. Backup em `Validation/MinimapTop/Before`. Compila; não visto em partida.

## 2026-12-10 — Koh sem aparência transparente (passada só de profundidade) (Claude)
- **Causa:** para o escudo/arma/moto não piscarem, todos os materiais do Koh tinham `_ActorZWrite = 0` (ajuste do Codex). Sem o Koh no mapa de profundidade, o pós-processamento (oclusão ambiente, ligada por padrão; névoa; desfoque dos diálogos) usava a profundidade do cenário atrás dele e desenhava sombras e manchas do fundo por cima do corpo, o que parecia transparência.
- **Correção:** `ActorSpriteDepth.shader` (subshader URP) ganhou uma segunda passada, `SRPDefaultUnlit`, que só escreve profundidade (`ColorMask 0`, `ZWrite [_ActorDepthPass]`, recorte em alfa 0,5 com o color key do Koh Clássico e o corte de água). Na passada de cor entrou `Offset [_ActorDepthBias]`. `ActorSpriteDepth.cs` dá ao corpo do Koh (`KohSpriteView.BodyRenderer`, fora da moto) um material próprio com a passada ligada, e às outras partes (equipamento, moto) viés −1, para não brigarem com a profundidade do corpo no mesmo plano. `GeneratedSource` mapeia o material gerado de volta ao original, então o corpo troca de variante ao montar e desmontar da moto. Outros atores não mudam.
- `Validation/KohDepth/Validate.cs` passou (GPU): sem a passada, um sprite atrás desenhado depois cobre metade do corpo; com ela, o corpo aparece inteiro (2304 px); uma parte no mesmo plano, desenhada depois com viés, continua inteira. Backups em `Validation/KohDepth/Before`. Não visto em partida (conferir escudo/arma nas 8 direções e a moto).

## 2026-12-11 — HUD Koh/familiares conforme referência e IA sob retratos (Codex)
Nova partial PartyVitalsHud:retrato56px,HPatual/máximoabaixo,nomeàdireita,HP/MPsimplessemornamentos;KohsemMP. ReusaKohStatusFaces(KohStatusFace) ecatálogomonstrosgenus/sapo;familiaresindicamsleep/poison/paralysis/blind/confusion/anger/speedporcor/cue,semgerarnovasexpressões. HPverdecheio,amarelo>20%,vermelho<=20%. Sófamiliaresativos;vida primáriausa_familiarHealth/FamiliarMaxHealth. StringsHPcacheadas. RetailArtdeleganovoHUD,reposicionaandar/ouro/settingsy132;logmobileabaixofooter175. MobileControlsOverlayremoveAddCollarIcon/ocultadecorlegada,PlaceFamiliarButtonsancora2moedasIAemrectsscreenabaixoretrato+HP;preservatap/hold/flip/efeitoPress. DesktopsemoverlaymostramesmasmoedasGUI(cliquetoggle,direitocomandos),bloqueiobusy/sono. LimitesdelogignorambotõesHUDqueestãoacimadesuaárea.
Validation/PartyVitalsHud Before/Preview/Validate/Mobile/result,final-preview.pnginspecionado. Editorparado31checks(layout640/854/1138,cores,status)+4checksRectTransformprefabrealPASS;compilePASSConsole0erros0avisos. Préviafechada/GOstemporáriosdestruídos. SemPlay/build/saves/mobilefísico. Fixtureinicialconfusãofalhouporreusaratorcomsono;testeisoladoéPASS,semfalharuntime. CODE_INDEX514C#;Graphifyqueryfalhouuvtrampoline;graph_explorerleuGRAPH_REPORT/mapadependências.


## 2026-12-11 — Ajuste HUD torre: HP sem espacos xxx/xxx, area minima88x24 sempadding e largura medida888/888;IAabaixo comgap. Gearmobile settings ativo celula0,0 ao ladoWait1,0,138x93 igualdemais. Ouro+andar centradosrodape,safeareainferior;gear desktopfallbackrodape,cidadepreservada. CompilePASS/Consoleatual0erros0avisos;preview999/999 tresunidadesinspecionado e5checksOverlayPASS. Validation/PartyHudLayout Before/Preview/Mobile/preview.png. SemPlay/build/saves/aparelhofisico.

- [complete] 2026-12-11 — Scarlet Wand na ferraria: BarryStock Wand subtype6,300G,andar10,mesmo gateflag de Stream7. TesteEditor tabela PASS floor10/preco300,compilePASS semsaves. Validation/ScarletBlacksmith/Before. Ourocompacto:larguramedida6digitos com30pxicone/margem,min96 versus130anterior;10GUIgapautomaticoLift real,bodysemPadding;preview999999inspecionado,regressaoOverlay5checksPASS. Validation/CompactGold. SemPlay/build/aparelho.


## 2026-12-11 — Beldo bracoKewne retomado:3geracoesbuiltin;attack2dir1linha rejeitada(.723..788),f141individual aprovado(.8053),dir2f10aprovado(.863),demais4rejeitados(.697..769). prepare.register preservamelhorquadro/candidates;f009restauradodastand2aprovada. Todosguidesporlinha preparados. NenhumBossHDinstalado;proximo:gerarf140/f139/f138 e148/147/146/145individualpelasilhueta,uniformizarstand2 ecompletarlaugh2/fusion/summon eformasword,entaoempacotarinstalarvalidar. Fontes/promptsderivadosREADME/raw/result ArtExperiments/BeldoArmHD. Pillowlocalexigerequire_escalated porpermissao sandbox;comandoverificadorexecutou. Geracoesnaoadotadasnaoruntime.


## 2026-12-11 — Minimapa centralizado verticalmente e final Beldo
- MiniMap.MinimapPanelRect usa Screen.height/2 tambem recolhido; desenho e hitbox compartilham o mesmo retangulo.
- Beldo humano HD: idle usa 5 cels por direcao (antes2),90ticks/60Hz=1.5s; idle e caminhada usam o clock/ticks do proprio layout, sem espremer ciclo em turno rapido. Demais especies eformasbraco/espada preservadas. Reaplicar idle se regenerar com calm_hd_idle/single_hd_idle.
- PlayBeldoHomecoming libera musica anterior antes da chuva; PlayAreaMusic bloqueia cueTown durante cena/pendingTown, preserva HeroFinale/KohHouseTheme nasfasesexistentes.
- VideoInput prioriza creditos, aceita duplotoque tambem durante Prepare/semplayer,ignora hitboxesmobile nessa tela e despacha SkipBeldoCredits antes decomparacoes deplayernull. RegisterVideoDoubleTap compartilha reconhecimento commouse/touch semduplocontar dispositivos.
- Editorparado:35checksPASS (minimapa3expansoes,guardMusicTown,TouchscreenEnded/recognizerduplo/lento/misto,Skipsemplayer,8direcoes5idles/ticks);BeldoFloor40HD5regressoesPASS;compilePASS/Consoleatual0erros0avisos. Validation/FinaleHudFixes/Before,Validate.cs. O EditMode nao expoe wasReleasedThisFrame para eventosDynamic; fixture usa eventoEditorEnded+mesmoregistrador,nao valida gesto emcelularfisico. SemPlay/build/saves;audio naoouvido epartidafinalnaoreproduzida.

## 2026-12-11 — Golpe final Seraphim: implementacao visual parcial
BeldoRescueScript fecha janela antes de BeldoSwordStrike (antesapagavasotexto eportraitcontinuava). Novo TowerGameController.BeldoFinalStrike.cs separa preparo.8s,salto.46s/arco.9,impacto.36s,recuperacao.22s;dano999uma vezdepoisdosalto,posesattackexistentesHD/Classic,naowalknoar. Cancela geracaoantiga e finallyrestauraposicao/posequandomesmageracao. Beldo.cs perdeu coroutineantiga. Fonteconfirmada:finaleDUNGEON.BIN~0x135E300;NAOidentificadarotinaexatadecharge/jumporiginal,tempos/arcoinferidos,naoparidadeintegral. Naofoigeradafolhadedicadafinalstrike,usa3celsattackexistentes;naodeclararanimacaocompletadooriginalresolvida.
CompilePASS/Consolependente;Editorparado11checksPASS trajetoria/apoio5amostras/duracoes/fechamentopainel/stalegeneration;semPlay/build/saves. BackupValidation/SeraphimFinalStrike/Before. Proximo:localizarcallbacknative posesKohfinalgolpe,extrairframes/ticks e substituiranticipacao/saltocomposesoriginais;previewGPUsequenciacompleta comKohSeraphimBeldo evalidarimpactounico. Subagentegraph_explorer falhoulimiteuso;GraphifyCLIuvtrampoline.


## 2026-12-11 — KohattackHD posecostastorta:ultima linha r4c0/c1 (indices12/13) redesenhadaimagegen comcintura/pernasvoltadascostas;registradaalphanobboxoriginal54x126 para preservarapoio/escala. Resources/Reimagined/Tower/KohActionsHD/attack.png576x960;13outroscels pixelidenticos,meta/pivos/timing/Classicpreservados. ArtExperiments/KohAttackBackFix Before/before-cell/generated/Install.ps1/result.json(0outsideTargetDifferences);previewfolhainspecionado. EditorAssetImport+HdPoseFrame2celsPASS,compileup_to_date,Consoleatual0erros0avisos. SemPlay/build/saves. ReaplicarInstall.ps1aposexecutarbuild_koh_action_hd antigo. Prompt:reparar anatomiawaistpelvislegs na vistacostas mantendoidentidade/roupa/ancora,geradorbuiltin.

## 2026-12-11 — Mobile usability: drag, preferences and startup

- [needs test] 2026-12-11 — Mobile UX sete pontos implementados: HudForm drag+proteção contra clique ao soltar/slider, inventário mobile contínuo; descrições por toque persistentes; mapping mobile só Gamepad conectado. Configurações>Efeitos gráficos: tamanho75–125%,opacidade25–100%,canhoto,30/60FPS default30 persistidos. PWA MB de streams sem cópia integral+Wi-Fi+dica iOS única/standalone/iPadOS. CompilePASS Consoleatual0/0;Editor67layout+14drag/tooltip,Node32web PASS;previewinspecionado. Validation/MobileUsability README/Before/resultados. SemPlay/build/saves. Próximo: buildweb e aparelho Android/iPhone para gestos/gamepad/FPS/memóriaSafari (não medida), verificar integração do contador comloader/cache reais. MB conta resposta possivelmente descomprimida, não total de rede garantido.

Ownership: TowerGameController.MobileListDrag/MobilePreferences new partials; HudForm, MobileInput, Inventory, CrispText, Settings, Graphics, MobileLifecycle edited. MobileControlPreferences and MobileControlsOverlay.Preferences cache authored layouts and persist settings; original movement scale retained. PWA index + mobile-startup.js + ServiceWorker. Documentation/CODE_INDEX regenerated. Detailed test limits and sources: Validation/MobileUsability/README.md. Graphify MCP queried; graph explorer mapped dependencies read-only, CLI uv trampoline failed; no source graph rebuild required for the small UI partial extraction.

## 2026-12-11 — Auditoria feedback de ações (somente diagnóstico)

- [complete] 2026-12-11 — Auditoria feedback jogador: Documentation/PlayerFeedbackAudit.md lista11contextos silenciosos+6parciais,34familias;395scripts/170pontosUI43arquivos. Levantar semalvo,cidade/torre;ordensinvalidas;waitvazio;interactvazio;parede;apostas;sortnoop;motoimpossivel;zoom/manuallimites. P01UIsemhighlightproprio (textoherdadodiminui),P02IAdesktop,P03cue616NULL,P04Sand,P05timeoutbinding,P06downloadgaleria. Cues57:54metadadosvalidos,614/615/616NULL ambosestilos;614enumsemconsumer,615Viperextra. PreviewGPUhover606textpixels/chrome0/selecaopositiva14080;Console0/0;semPlay/build/saves/runtimechanges. Validation/PlayerFeedbackAudit CSV/hashes/evidencias;proximo se autorizado:recusas,turnopulsosematraso,cue616,hovercompartilhado;depoisjogaraparelhoPC/mobile. Naoehcertificacaoaudiovisualintegral.

## 2026-12-11 — Saidas e carga do cristal na segunda torre

- [complete] 2026-12-11 — Segunda torre: elevadores dos andares exibidos10..100 multiplos10 oferecem Subir/Sair/Cancelar;100soSair/Cancelar,plataformaativa semandar101. CrystalWind consome1item/turno normal e mostra “O cristal está carregando”;10turnosAPOSativacao,uso repetido adianta1extra alemturnoconsumido (10->8). DeadlinefechaFinalPhase aposvitals/callbacks,prioridademorte,retornomagiconormal. Mantemcargaentreandares/checkpoint(windCrystalCharge,oldsave0);resetnovarun/saida/carregamento. Primeiratorreimediatapreservada. WindCrystalCharge/SecondTowerExit+hooksItemCommands/Effects/Movement/Run/ReturnMagic/Checkpoints/SaveSystem/Floor/Mesh/Interaction/Ground. CompileConsole0/0;315checksEditor+PartyWalking424+WindCrystalTurnPASS,2previewsinspecionadas;Validation/SecondTowerReturn README/Before/result. SemPlay/build/saves,teleportecompletoempartidanaoexecutado.

- [complete] 2026-12-11 — Botao mobile da moto oculto dentro de construcoes: RefreshMobileBikeButton exige !_interior e compra na cidade; Wait na torre preservado. Atualizado por RefreshMobileInput a cada frame, reaparece ao sair. CompilePASS; backup Validation/BikeInteriorVisibility/Before. SemPlay/build/saves; teste visual em aparelho nao executado.

- [complete] 2026-12-11 — Auditoria de fluidez/conforto: Documentation/FluencyReview.md registra6oportunidades (buffercurtoinput,prefetchmobilelimitado,histereseporta,decodeadaptativo,cacheHUD,barrasanimadas),fontes e limites. Semruntime/Play/build/saves/benchmark;priorizar medirP95P99. Feedback aprovado anterior continua pendente conformecheckpointproprio.

- [complete] 2026-12-11 — Fluidez6melhorias+feedbackaprovado: bufferunico100ms ataque/lift comcancelamentos;prefetchmobilepredioproximo8MiB comprimidos/1background,histerese2tiles/retenção22;decodeadaptativo0,5..6ms/30-60FPS,Stopwatchreusado;HUDmedidaemcache,barras150mssematrasargameplay. Liftfalha28cs/som/1turnotorre,cidadesemturno;roleta0recusa,manualextremosdisabled,Sandmensagem,timeoutCancel,DownloadBaixando,hover/pressedcompartilhados/IA. Cue616VABbanco6NTSCrecuperado1,84s,AssetMode2estilosPASS,renderSPUaproximacaoconformeTool. Validation/FluencyPolish README/Before/hashes/45helpers+25feedback+4cache+12posesPASS,PartyWalking424/FamiliarPriority200/WindCrystal/DecoderGPU PASS;previewsinspecionadas,compileConsole0/0. SemPlay/build/saves/benchmarkFPS/aparelhofisico. CODE_INDEX526C#,GraphifyupdateCLIuvtrampolinefalhou. Demaiscontextosauditorianãosolicitadospermanecem. Próximoempartida:medirP95P99,rede/memória30/60FPS/frioquente.

- [complete] 2026-12-11 — Segunda auditoriafluidez: Documentation/FluencyReview2.md registra6novasoportunidades confirmadas no codigo:prioridadeconversao,memoriadecodificadadurantearea,admissaoemBytes,NPCcellsdirty,cachetextoparcial,erro/retrydownload. Semimplementarotimizacoes/benchmark;backpressure existente/minimapa/cache reconhecidos para nao repetir trabalho.
- [complete] 2026-12-11 — Chero somentedepoisdoeventoNico fora cena: gate flag5213oustage>=13,salvoslegados;stage10atorsoiniciachegada porproximidade(semdependenciadeatorvisivel);arrivedsalvosemavancostage retoma fala,cast11/12preservado. StoryActors/NicoFountainStaging;Validation/CheroAppearance Before/32checksPASS/README. CompilePASS,semPlaybuildsaves/cenainteiraexecutada.
- [complete] 2026-12-11 — Menufamiliares:Position8slotssemcolarazul;reservaoutrocolar sóHasBlue;UpDownpulamFuse disabled inclusiveTrollequipado;predicatecompartilhadonavegacao/desenho. AjudaWordWrap/alturamedida/reserva rodape,seletordirecaomaislargo e painel200px. FamiliarMenuLayout/FamiliarOrders/InventoryMenu,Validation/FamiliarMenuPolish Before/142checksPASS/2previewsinspecionadas,compilePASS;semPlaybuildsaves/aparelho. CODE_INDEX527C#.

## 2026-12-11 — FluencyReview2 implementado e clique da engrenagem no navegador

Seis itens implementados: scheduler de download/decode por sala/Wanted/distância; leases explícitas e descarte seguro na mesma área para TownExteriorArtView e TownInteriorScene; admissão estimada de bytes temporários somados ao cache/reservas, incluindo blobs prefetched; NPC reservations incrementais com contagem e resets; CrispFit LRU4096/expulsão512; falhas Wanted/aliases com aviso discreto/retry manual sem loop e notificação de aliases novos. AssetMode.LoadForOwner e StreamedTextures.ReleaseOwner/ReleaseOwnerPath; exterior 28 carregar/40 restaurar native e liberar, sem soltar atlas ainda usado por outra superfície. Interior renderer desliga antes da destruição de materiais; Classic restaura antes de soltar leases. Prioridade do interior reaplicada após ClearGenerated. Legacy Get conserva grace period da geração atual/anterior (pin permanente teria retido todo monstro); leases ativas protegem qualquer geração. Não é hard cap de RAM: assets ativos podem passar do orçamento; tamanho comprimido é proxy raw, sem manifesto novo.

Engrenagem: cidade gear e closeDoor do menu ocupam o mesmo canto. Ao abrir por pointer-down e ocultar a canvas, CaptureMobileGuiTap aceitava a release no novo menu. Settings/MobileInput agora possuem o gesto até soltar, consomem o tap e os eventos mouse nativos de abertura; toggle também exige release quieta antes de outra pressão. Cancel separado continua funcionando. Teste InputTestFixture isola/restaura Input System; probes iniciais sem fixture não performavam action em Edit Mode e não serviram como prova.

Unity compile PASS, Console atual0/0. FluencyReview2 NPC6/LRU5/admissão13/consumidores5/streamingintegração23 =52 PASS; Settings gate9/inputreal10 =19 PASS. Total71 checks Edit Mode, sem controlar Play/build/saves/aparelho. Evidências/backups Validation/FluencyReview2 e BrowserSettingsClick; relatório atualizado Documentation/FluencyReview2.md, CODE_INDEX528 C#. Graphify consulta e update falham no uv trampoline; relatório de grafo local consultado por graph_explorer. Sem benchmark FPS/latência/memória real e sem build WebGL; confirmar visualmente no navegador o clique e medir campo em celular. Nenhuma arte/qualidade de textura foi reencodificada.

## 2026-12-11 — Música Redesigned da Fortune Teller e repertório do Chero

Arquivo fornecido `../_Redesigned assets/music/fortune-teller.mp3` copiado sem reencode para StreamingAssets/Media/Reimagined/Music/FortuneTeller.mp3 (4.876.665 bytes; SHA256 34ed0b03bc01c3a3ca74c57169232ce0b7f0b4340055d57b2868ff0f30963103). Cue lógico FortuneTeller em Music.cs e AdoptInterior/FortuneHouseInterior. MusicFileName resolve overlay MP3 no Redesigned e Town.ogg no Classic, preservando a trilha anterior e suportando troca de estilo no mesmo local. CheroSongs inclui Fortune Teller/Vidente; picker filtra a faixa exclusiva quando Classic e mantém índices/Cancelar consistentes. Todas as reproduções usam PlayAreaMusic/stream de BGM existentes; nada incorporado como AudioClip Resources/data.br.

Manifest media_overlay atualizado pelo gerador oficial com Music/FortuneTeller.mp3 marcado exclusivo (*), uma única linha adicionada. Unity compile PASS/Console0erros0avisos. Fixture Edit Mode13checks PASS resolve HD/Classic/manifest/repertório/troca de estilo; UnityWebRequest AudioType.MPEG decodificou o MP3:200,016s,2canais,48kHz/9.600.768samples. Não tocado em alto-falantes nem controlada partida; sem Play/build/saves. Hash origem/destino idêntico; Validation/FortuneTellerMusic Before/result/audio-result/file-result. CODE_INDEX atualizado; Graphify consulta indisponível uv trampoline, graph_explorer confirmou relações locais. Não se afirma audição/teste em aparelho.

- [complete] 2026-12-11 — Auditoria fluidez3 concluida: Documentation/FluencyReview3.md lista fila decode orfa (reproduzida EditMode Validation/FluencyReview3/OrphanQueue.cs), colisao global cidade, ancora depth, tres caches GUI e upload PNG fallback. Cinco oportunidades ainda nao implementadas; sem benchmarkFPS/Play/build/saves.
- [needs test] 2026-12-11 — Ouro/andar independentes de left-handed: RetailArt.DrawRetailTowerHud remove desvio pelo Lift e mantem centro inferior/safeBottom/dimensoes. Backup Validation/FixedFooterHandedness/Before, verificacao fonte PASS. Editor em Play: nao houve fixture/compile/preview nesta alteracao; proximo conferir canhoto ligado/desligado e espacos em telas estreitas fora Play.

- [complete] 2026-12-11 — Stats sobre minimapa: DrawGameGui desenha mapa em coordenadas de tela antes dos paineis modais. InventoryMenu status ate320px; InventoryPanels remove teto222px e reduz faixa auxiliar76->56 liberando20px; status nao amplia fonte+6, nivel reserva64px, HP/MP largura inteira, magias abaixoEXP em largura inteira com20px/linha, item carregado separado. CompilePASS Consoleatual0erros0avisos; previewEditorisolado Koh+Kewne999/999 inspecionado Validation/StatsMenuSpacing/preview.png, semPlay/build/saves. BackupBefore. Nao testado em aparelho; conferir nomes extremos e telas estreitas. (Codex)

- [complete] 2026-12-11 — Guy prologo: PlacePrologueActor agora adiciona ActorSpriteDepth e interior, como SpawnActor; prefab nao tinha componente. Atlasstanding/kneel completos inspecionados. Rota real inativa5checksPASS; GPUwallrestaura9604pixels,19306visiveis=referenciasemparede. Weedy idle .5velocidade (pedido estetico), walk/acoes/clips/arte preservados; LateUpdate real ratio.5PASS. Validation/PrologueCastFix Before/fixtures/resultados; semPlaybuildsaves/cenacompleta.
- [complete] 2026-12-11 — Falas moradores lago: removido gate fountain em FountainResidentTalk e adicionado center_miru no dispatcherTownStories. Oito rotas retornamtextonaofazioEditorinativoPASS; paginasoriginais/variantesprogresso mantidas, vendedorcontinuaexigindofonte. FontesTOWN.BIN0x2CE000 e offsets no codigo. Validation/LakeResidentDialogue Before/result. Anteciparconversasantesfonte e pedido do dono, nao paridade de spawnoriginal.
- [in progress] 2026-12-11 — Dialogo mobile abrebaixo desdeprimeiroquadro: DrawMessageWindow ignora boundsantigos doscontroles quando speaking, pois controles saoocultos. CompileprevioPASS; previewisolado texto/rodape inspecionadoaposinicializar_visibleDialoguefaltantenofixture. Proximo: comparar frames comcontrolsvisiveis/ocultos eConsole aposcompilacaotutorial. Validation/DialogueInitialBottom.
- [complete] 2026-12-11 — Skip tutorial starter gear: rota sem tutorial (`_starterJoinedThisRun && !_tutorialRun`) coloca Copper Sword (subtype 2) e Copper Shield (subtype 4) no cômodo mais próximo do destino de entrada após os três passos. Equipamento idêntico já gerado é movido preservando `Param`/`Flags`; itens, traps de layout e tiles ocupados são respeitados. `TowerGameController.SkipTutorialGear.cs`, hook pós-loot em `TowerGameController.Floor.cs`; fixture `Validation/SkipTutorialGear/Validate.cs` e `result.json`: 16 seeds PASS, guards, relocation e idempotência. Unity compile PASS, Console 0 erros/avisos. Sem Play/build/save. Backup em `Validation/SkipTutorialGear/Before`. Graphify CLI falhou (`uv trampoline failed to canonicalize script path`), sem relatório disponível. (Codex)

- [complete] 2026-12-11 — Dialogo com botoesnatela abre direto no rodape: speaking ignora geometriaantigadoscontroles, logmantemdesvio. CityControls real empreviewisolado visivel->oculto produz PNGs byteidenticos SHA2569667ac2e8f3449658b19452942b48f6164c27a2ab48379b3bd4b64bda19a40a6; texto/posicaoinspecionados. Validation/DialogueInitialBottom Preview/Before/result. Fixtureinicial sem_visibleDialogue falhou efoicorrigido; runtimecompila/Consoleatual0erros0avisos. SemPlaybuildsaves/aparelhofisico.

- [complete] 2026-12-11 — Options: antigo Menu renomeado literalmente Options no cabecalho TitlePage.Options e opcao tela titulo, ambosidiomas conforme pedido. Settings reordena Auto-picking7/Botoesnatela8/Retornotitulo9/Porta10; navegaçao, scroll (titulo oculta9), click e confirmacao ajustados juntos. Backup Validation/OptionsMenuOrder/Before; diffrevisado, compilePASSConsoleatual0erros0avisos. SemPlay/build/saves; layoutvisual nao repetido. (Codex)

## Game language selector (2026-12-11)

- `GameLanguage` now recognizes `en`, `pt-BR`, `de`, and `fr`, exposes current code/index/display name, and cycles in the requested order while preserving the existing `Portuguese` compatibility property and `Select(code, save)` API.
- `Text(en, ptBr)` keeps the existing Brazilian Portuguese argument path. German/French resolve the exact English source string through `Resources/Localization/EuropeanMenu.json` (`entries` with `en`, `de`, `fr`) and fall back to English. Catalog data is loaded and indexed once on initialization/first German/French selection, outside the frame loop, through `AssetMode.Load`.
- Settings row 2 shows only the current language; confirmation/click moves forward and left/right moves in the selected direction. `GameLanguageTests` covers cycle order, display names, legacy Portuguese flag, translated lookups and fallback using `save:false`; it snapshots/restores GameLanguage's private cached state. No Unity test/compile run here.

- [complete] 2026-12-11 — Seletor4idiomas en/pt-BR/de/fr mostra1valor; clique/confirm/rightproximo,leftanterior,savecompativel. Catalogo260paresNOVOS(naoPAL),156chavesmenus,4templatesJordacomremap; cultura/cachedoandar/nomeSecondTowerajustados. CompileConsole0/0,GameLanguageTestsPASS,8paginasJordaF9PASS,85glyphsPASS,placeholders e2previewsinspecionados. Documentation/EuropeanLanguages.md eValidation/FourLanguages;semPlaybuildsaves.
- [blocked] 2026-12-11 — TraducoesORIGINAISalemao/frances: fontePAL/SLESnaoencontrada,workspaceapenasNTSC-USLUS00614. Perguntadoaodonoocaminhodosarquivos;catalogoatual e traducao nova, dialogossemchavevoltamEN. Proximo:obterlocalizacaoDEFR,parearoriginaisEN eimportartabelas(dialogos/itens/restaurante/loja). Nao declararjogointeirotraduzido. VerDocumentation/EuropeanLanguages.md.


### 2026-12-11 — Shop page click and mobile InputControl lifecycle (Codex)
The previous-page arrow uses ShopArrowButton/CrispButton. CrispLabel and its shadow painted via GUI.Label only on Repaint; those calls allocate control IDs only on that pass, changing IDs of subsequent buttons relative to input events. Replaced these paint-only labels with GUIStyle.Draw, preserving crisp scaling/text/shadows without allocating IDs. The isolated EditorWindow probe records identical IDs around a real CrispLabel on Layout/Repaint (315/316), in Validation/MobileControlRebind/ids.txt. Full shop gameplay click was not driven; an initial SendEvent probe did not deliver mouse events and is not considered a passing end-to-end test.
OnScreenControl 1.20.2 controlPath setter directly calls SetupInputControl without detaching the prior control. MobileControlsOverlay now disables/restores the component around changed paths, including confirm/throw and construction paths; identical paths are no-ops and initially disabled controls remain disabled. An ExecuteAlways isolated OnScreenButton subclass exercised 40 active rebindings and final release successfully. Initial fixture without ExecuteAlways could not activate lifecycle in Edit Mode; corrected fixture passed. No vendor package modifications.
Compile PASS; current Console 0 errors/0 warnings. Editor stopped, no Play/build/save changes. Backups and evidence Validation/MobileControlRebind. Graphify query failed uv trampoline; CODE_INDEX consulted.


### 2026-12-11 — Previous shop arrow blocked by mobile stick (Codex)
Owner confirmed the prior CrispText change did not fix this issue. Reproduced the concrete hit-test overlap: CityControls at 1681x946 blocks the previous-arrow center (305.48,230.59 screen bottom-left coordinates). OnGUICore returns before drawing the shops when BlocksGuiEvent sees that control, and CaptureMobileGuiTap also rejects the same point. The next arrow lies beyond the stick. Added ShopTouchMenuOpen covering Barry/GeneralStore/MonsterShop/construction/dumpling stall; MobileControlsWanted hides the overlay while those menus are open, preserving the existing release/hit-test exclusion in SetVisible. Controls return on closing.
Validation/ShopPreviousClick contains original overlap, backup, actual GeneralStore window fixture, 20 complete MouseDown/MouseUp clicks (10 previous and 10 next), and 23 visibility/hit-test checks across every shop enum page, close restoration and user-disabled state. Earlier SendEvent probes were offset by the EditorWindow 26px title bar; corrected coordinates delivered real events and changed selection 5->0->5. Compile PASS, Console 0 errors/0 warnings. No gameplay/Play/build/save writes. A physical touch device was not tested. This supersedes the prior claim that text IDs explained the persistent arrow failure.


### 2026-12-11 — Independent on-screen joystick option (Codex)
Owner requested a separate joystick toggle, with the existing toggle controlling only other buttons. Added On-screen joystick / Joystick na tela at main Settings row9, between Buttons8 and Return title10/door11; keyboard/controller navigation, title-only skip and scroll indexing adjusted. Separate `ad_settings_on_screen_joystick` PlayerPrefs key, load in InitializeSettings, save on explicit toggle. Default is RuntimeDeviceProfile.IsMobile (including mobile browser/Simulator) or explicit Editor mobile preview; native desktop AND desktop browser default off. Existing buttons default WebGL/mobile on remains unchanged. Stored choices override defaults independently; no migration from the old all-controls preference, as requested for the new default.
New TowerGameController.OnScreenJoystick partial centralizes joystick preferences and shared settings refresh. MobileInput keeps the overlay if either group is wanted and applies both flags during creation/refresh. New MobileControlsOverlay.Visibility caches CanvasGroups once for authored movement group (and fallback base+handle) and individual action buttons; hides graphics/raycasts without disabling official OnScreenControls or recreating their virtual device. Custom hit-tests/bounds ignore hidden groups; switching releases held virtual inputs. Camera gestures remain available when either group is visible. Size/opacity/left-handed preferences also remain available when only joystick is on. ShopTouchMenuOpen still hides the whole overlay to preserve the shop arrow fix. Added German/French new-label/help translations to the existing custom catalog.
Validation/IndependentJoystick: 138 EditMode checks cover both City/Tower prefabs, four combinations, CanvasGroup alpha/raycasts, pointer exclusion, menu roundtrip, global hide, independent overrides and mobile preview/default; 5 Settings navigation checks; read-only Portuguese options preview inspected. No PlayerPrefs writes in fixtures (fields/reflection only; runtime setters intentionally persist). Compile PASS/Console0 errors0 warnings, no Play/build/device testing. Backups Before; CODE_INDEX regenerated532C#, Graphify query/update failed uv trampoline before indexing.

## 2026-12-11 — Espanhol terceiro idioma
Catálogo local Spanish.json com 2544 entradas e 201 variantes formais (Ghosh/Dr.Hal/Jorda/Beldo). GameLanguage partial traduz antes de typewriter, preserva nomes/teclas e trata templates por especificidade; CrispText/HudText/log-before-wrap e prólogo/Beldo/homecoming integrados. LivroWeedy50 e GeneralStore32nomes lacunas corrigidas; extrator ignora catálogos de saída e reconhece description/name pareados e schema loja. Startup WebGL reconhecees. Editor2544exact+290templates+402formal+109glyphPASS,3NUnitPASS,previewOptionsinspecionado,JSsyntaxPASS; compilaçãoPASS. Evidências Validation/SpanishLocalization; Documentation/SpanishLocalization.md. SemPlay/build/saves/aparelho; cobertura estática não certifica todos os caminhos dinâmicos. PAL alemão/francês em investigação separada, original agora fornecido pelo dono.

## Spanish JSON localization coverage — 2026-12-11

- `Tools/extract_localization_sources.py` now captures the dynamic `GeneralStock` tuple source and the runtime-visible name fields from WeedyBook, Monster Shop eggs, and the egg catalog. The General Store's `catalog.json` names are marked as source aliases; they are not used for the displayed stock labels.
- `Validation/SpanishLocalization/general-store-es.json` contains 42 pairs: 32 source aliases, 6 missing labels from `GeneralStock`, and 4 non-proper Monster Shop labels (`fire wall`, `ice wall`, `storm wall`, `rock`). All 42 pairs and the 50 WeedyBook descriptions are present in `Spanish.json`.
- `Validation/SpanishLocalization/coverage-gaps.json` records one remaining presentation gap: Monster Shop appends `egg.name` directly in the buy/sell rows and purchase notice, so the four translated spell labels still need a runtime locale lookup. Proper monster and character names remain untranslated.
- QA: extractor completed, reported 36 GeneralStock tuples and 185 JSON name fields; 42 sidecar pairs were unique and matched the runtime catalog, 50 book translations matched, and placeholder/tag checks passed. No Unity runtime or catalog code was changed in this audit; no Editor/build/Play check was run.

## 2026-12-11 — Naturalização de falas em português

Revisei falas da Nico, da Selfi e de moradores da praça em `TowerGameController.NicoStory.cs`, `TowerGameController.SelfiStory.cs` e `TowerGameController.FountainTownspeople.cs`. Ajustei construções literais do inglês, frases pouco idiomáticas e pontuação para soarem mais naturais em português brasileiro, preservando o sentido, nomes substituídos e quebras usadas nas janelas. Não alterei o texto inglês nem as falas formais de Ghosh, Dr. Hal, Jorda ou Beldo. A alteração foi textual e revisada pelo diff; não rodei testes nem compilei nesta etapa.


## 2026-12-11 — Visitas de despertar com Weedy, correção do poço e catálogos

Weedy agora usa seu ator visível nas visitas de despertar da Nico e na visita pós-Beldo da Wreath. WakeUpCompanion é um partial próprio: salva posição/rotação, caminha simultaneamente com a visitante desde a passagem, espera sua linha, retorna pela porta antes de continuar o diálogo e entra novamente na segunda fala da manhã da Nico. O comando de saída não altera a IA/residência permanente. Versão de cena invalida walkers/callbacks antigos; ClearGenerated restaura o ator ou remove a instância temporária. A preparação respeita derrotas e os eventos especiais sem fala da Weedy; NicoPow não substitui mais a manhã de desmaio. Outros visitantes continuam começando na posição anterior. StoryAsk rejeita NPC destruído antes de GetComponent; NicoMorningPow recupera a instância atual nas escolhas adiadas.

Validation/WakeUpCompanion/Validate.cs executou 53 verificações em objetos isolados, três casas, chegada paralela, duas entradas, espera pela fala, saída antes da continuação, restauração e callback obsoleto/guard de NPC destruído. Compilação passou. Não houve Play, saves ou inspeção da cena inteira com câmera e arte.

RemoveHalWell passou a executar antes do recorte de ApplyTownConstruction. A amostra de grama x28/z87 podia desaparecer quando um lote construído cortava o modelo, fazendo a guarda manter o poço mesmo com a contagem de triângulos aceitável. A ordem nova usa o tile intacto e permite que o lote recorte a grama reposta depois. Validation/HalWell/ValidateCurrent.cs passou 9 verificações: OBJ atual com144 triângulos removidos e32 de reposição em16 tiles, limites/altura/material/idempotência e recorte parcial. O overlap foi simulado sem ler/gravar a partida do dono.

Catálogos finais e limites: Documentation/SpanishLocalization.md (3.116 entradas,277 variantes formais;3116 exatas/413 templates/554 caminhos formais/110 glyphs) e EuropeanLanguages.md (1.016 correspondências oficiais PAL,897 cidade/74 torre/45 final;4064 Text+4064 Dialogue nos dois estilos,89 glyphs). Quatro GameLanguageTests passaram. EuropeanPAL contém proveniência por arquivo/offset e hashes; ambiguidades e fragmentos de restaurante incompatíveis foram excluídos. Não significa cobertura integral dos textos modificados do remake. Graphify CLI continua falhando por uv trampoline; CODE_INDEX regenerado. Sem build, Play ou saves.

A rota dos dois visitantes ignora a colisão um do outro durante o planejamento, mas mantém os demais moradores, paredes e móveis bloqueando. TownPositionOpen preserva sua assinatura e delega a TownPositionOpenCore com parceiro opcional apenas nas rotas de despertar. Isso evita a passagem estreita ficar bloqueada pelo próprio par. A fixture final usa NPCs habilitados e confirma que a colisão normal continua ativa.

Acid Rain: dano de área com os inimigos da sala, fallback de três células em corredor sem sala, gotas verticais e impacto FX_Water. Valores de alcance e poder16/32 são reconstrução do remake; ainda não se identificou a rotina retail que prove esses limites. Validation/AcidRain registra teste de dois alvos elegíveis, outra sala/morto/sagrado/submerso, limites2/3/4/5 e contagem de cues/logs. Earth Shield (subtype10) interrompe QueueKrakenShock antes do dano retaliatório: impacto12,escudo0,sem escudo3; nenhuma alteração no Burning Skin. Compilação e Console atuais0/0,semPlay/build/saves.

## Complemento — revisão oral PT-BR

Após revisão adicional, troquei construções que soavam formais ou calcadas no inglês por fala mais cotidiana da Nico, Selfi, Cherrl, Vivian e moradores da praça. Evitei artigos imediatamente antes de `{name}` onde o nome inserido pode ter qualquer gênero. Os textos ingleses, lógica e falas formais de Ghosh, Dr. Hal, Jorda e Beldo foram preservados. Diff estático e placeholders conferidos; sem testes ou compilação nesta revisão.

Complemento da validação de Weedy: ausência do residente cria NPC_Weedy.prefab real com renderers, marcado temporário e removido no cleanup; fixture final53checksPASS. Revisão PT compilada pelo root, Console atual0erros/0avisos.


## 2026-12-11 — Continuação da revisão PT-BR: família, moradores e Patty/Mia/Fur

117 literais de texto ajustados em HomeResidents, AmbientTown e TownStoryServices, comparados ao snapshot desta tarefa em Validation/PortugueseReview2/Before. Mais naturalidade nas falas de Wreath/Weedy, bar, biblioteca, restaurante e nas rotas Patty/Mia/Fur: pedidos/refeições, despertar, livros/óculos/piscina, provocações e arrependimento. Preservadas a timidez da Mia, as brincadeiras da Fur, a afetividade da Patty/Wreath e as falas de Ghosh presentes nesses roteiros. Dr. Hal, Jorda e Beldo não receberam alterações. Sem substituição genérica de pronomes ou conversão indiscriminada para gírias.

Validate.py comparou tokens C# e passou: somente strings, placeholders/valores numéricos/tags preservados,34 chamadas de falas formais intactas,nenhuma chave inglesa do corpus alterada. Placeholder duplicado em Patty755 foi detectado e corrigido antes da compilação. Unity recompile PASS, Console groundTruth0erros/0avisos. Documentation/PortugueseDialogueReview.md e Validation/PortugueseReview2/final-result.json registram exemplos e todas as trocas. Sem Play/build/saves; layout de todas as páginas e jogo inteiro não foram exercitados. Graphifyquery falhou por uv trampoline; nenhuma refatoração de classe ou mudança de comportamento foi feita.


## 2026-12-12 — Auditoria mobile sem alterar runtime

Documentation/MobileOptimizationAudit.md consolida código/configurações atuais: fila decode órfã ainda pendente, coordenação do budgetHD256MiB com cacheplain128MiB/LoadImage síncrono, apresentação de atores fora da câmera/cachedepth, colisão cidade por região e cache de geometria touch. Ganhos não medidos; prioridades para preservar arte/resolução. HeapWebGL512MB→2048MB confirmado emProjectSettings, requer dimensionamento pelo uso real; não somar caches/heap como RAM real. DXTsoftwareexpansão4x/8x já contabilizada, prioridades/admissão/leases/mobileRenderScale/AOoff já implementados. URPopaque/depthglobais0 descartam hipótese de cópia de cor mobile forçada pelo asset. HDRpermitido é teste opcional com possívelmudançavisual, não recomendação lossless. SemEditor/Pipelinealcançável,CLIausente; semPlay/build/benchmark/saves/alteraçõesAssets. GraphifyCLIuvfalhou. Subagentes read-only confirmaram streaming eYAML/overrides. FontesdocUnity paraheap linkadasnorelatório.

- [complete] 2026-12-12 — Beldo apos absorver Kewne: BossHD instalado233quadros/11clipes especiais em4096x2012 DXT5gzip3028635bytes. Silhuetas233/233 echeckoficial11clipesPASS;tempos/pivos/nativeBoss preservados. MonsterTurnSpriteView.Beldo/Reimagined eBeldoPrewarm selecionamHD nasformasarm/sword eReady tardio. Validation/BeldoFusedHD/ValidateInstalled18linhasPASS comdecoderreal,todasposes8octantes,Classicroundtrip;BossHD-preview.pngGPUinspecionado. CompileConsoleatual0/0;semPlay/build/saves/batalhacompleta. ArtExperiments/BeldoArmHD eTools/install_beldo_boss_hd.py.
- [complete] 2026-12-12 — Derrota comRunLoot0 mostra “Você foi resgatado da torre e voltou de mãos vazias”;carried>0 conserva valores e retorno sobrevivente intacto. TowerGameController.Run.cs;backupValidation/ZeroGoldRescue/Before,diff-check ecompilePASS. Fluxowakeuppreserva returnMessage;semPlay/build/saves.

- [complete] 2026-12-13 — Swipehorizontal torre gira facingatual45graus porpasso(left-1/right+1octante),independentecamera;TryTowerFace preservagates/semturno/semtranslacao. Cidade egestosverticais/pinchinalterados. MobileGestures.cs,backupValidation/TowerSwipe45/Before e16/16direcoes/wraparoundofflinePASS,diff-checkPASS. UnityconectorsemEditoralcancavel/CLIausente:compilacao eaparelhonaovalidados.

- [complete] 2026-12-14 — Auditoria de retorno do controle: não há outro caminho normal confirmado que deixe os guards presos; elevador, Go Up/Down, magia de retorno, turno, diálogo e foco têm limpeza/retomada explícitas. Documentado o risco de interrupção em `LoadInterior`/`LeaveInterior`: `_changingInterior` bloqueia `Update`, só é desligado no fim normal e não é restaurado em `OnDisable`. Sem `finally`, a coroutine interrompida pode deixar movimento bloqueado. Evidência/rotas/limites em `Documentation/PlayerControlRecoveryAudit.md`. Nenhum runtime alterado; sem Play/build/aparelho/saves. Próximo: proteger flag/fade com `finally` e validar interrupções numa fixture isolada.

## 2026-12-13 — Font16 / dialogue choices20 (partial, resume required)
Implemented: MinTextSize14->16, InventoryFitStyle clamps requested sizes to16, desktop body16/mobile18. Story choices20, wrap, padding4px top/bottom, measured CalcHeight+10px and existing scroll; shared choice row floor40. DrawInventoryButton optional fitText=false prevents InventoryFittedStyle from shrinking choices; shared2choice renderer uses20 too. CrispText comment corrected. Backups Validation/Font16/Before; font-sites.txt records42runtimefontsites. Diff-check PASS; CODE_INDEX regenerated. No reachable Unity Pipeline/CLI, therefore NO compile or visual validation, Play/build/saves.
Remaining (do not certify all game text or no clipping): shared2choice rows are still fixed40 and must measure long labels, reserve matching height in Prologue.cs:964/1022, Beldo.cs:435/442, Tutorial.cs:234/254, controller dialogue panel. CrispFittedStyle can shrink20 toward16 during pixel fitting; add explicit choice-size floor and ensure measurement matches draw. CrispStyle still honors source literals<16; inspect before clamping globally to avoid hidden overflow. Explicit15 remain Prologue1037/1042, Settings385, Tutorial243. Audit title dynamic font, damage/levelup animated scales, mobile uGUI labels (MobileControlsOverlay698), TMP/prefab/scene/UI/WebTemplate text. Inventory/shops/saves/familiar help/manual/settings/partyHUD need geometry review at16; expand/paginate/scroll rather than shrink. Test top/bottom with accents/descenders, all5languages and narrow screens, fontfaces, bothstyles, mouse/touch hitboxes. Next concrete step: fix variable-height shared2choice renderer plus all its panel reservations, then run isolated Editor typography previews when available. This is not a completed all-text migration.

- [complete] 2026-12-13 — GearHUD+50%26->39/inventory,35->52.5torre. Cidade touch ApplyCityGrid aposSwap:row0inventory/lift/gear,row1confirm/cancel/bike (esquerda->direita),138x93 gap6x8. SettingsativoCidade/topHUDocultoquandoOnScreenButtonsEnabled;preferenciascanhoto/tamanho continuamaplicadasaposBuild. Attack/map/face/run emlinhas superioressemcolidir;visibilidadepreservada,motocontinuagatecompra/interior. BackupValidation/CityGearLayout/Before;diff-checkPASS,indiceatualizado. Editor/CLIindisponiveis:semcompile/preview/aparelho/Play/build/saves. Conferircelularestreito ecanhoto.

- [complete] 2026-12-13 — RetratosHUDclicaveis/touch viaPointerButton:KohOpenInventoryItems,red/blueOpenCollarCommands(cache1/2),somconfirmrotasexistentes. Gatesbusy/inventory/menu/settings/dialogue/focus impedemclickatravesmodais. PartyVitalsHud.cs,backupValidation/HudPortraitMenus/Before,diff-checkPASS. Editor/CLIindisponiveis:semcompile/preview/clickintegral/aparelho/Play/build/saves. Pedidoengrenagemanteriorconcluido conformeregistroCityGearLayout.

## 2026-12-13 — Koh/familiar status panels and familiar prompts
Implemented in Inventory.cs: shared status layout for Koh/familiars (including hut/fusion callers), portrait48->60, health/equipment14->17.5, genus17->21.25, spell13->16.25, EXP13->16.25 with step18.75. Text rows use font-measured height (minimum32), portrait inset12, HP/MP separate from attributes, measured level column (minimum86, previously43 for spells), wrapping names/species/spells/held item/set bonus. Content height includes three spell rows and held item; undersized panels scroll, with wheel/scrollbar and existing mobile DragHudList. No-scroll path retains crisp matrix translation. Root status panel uses available height up to380 instead of280, preserving help/footer space. FamiliarInventory.cs rename/hut prompt width440, heading/button measured at20, fields/buttons at least44, margins20/gaps14.
Backups Validation/StatusReadable/Before and Validation/FamiliarPromptSize/Before; syntax-result.json: Roslyn5 parser zero syntax diagnostics for three changed files, diff-check PASS. This is NOT Unity compilation, type checking or visual proof. Unity status reported connection but no command/eval/console tools became exposed; unity absent from PATH. Graphify query/update failed uv trampoline canonicalization; CODE_INDEX regenerated. No Play/build/saves.
Next verification: with reachable Editor, recompile/read Console; render isolated Koh and two familiars with999/999, LV99, three spells, held item, long nicknames and all five languages, narrow/mobile viewport, wheel/touch scrolling to last row; inspect portrait top and spell level right edge; rename/hut confirm/cancel/name-entry. The broader all-text font16 migration remains partial per its own HANDOFF entry.

## 2026-12-13 — Status compacto, fechar, minimapa e transições
Substitui o scroll do status introduzido na rodada anterior: Inventory.cs mostra ATQ atual/max e DEF atual/max na mesma linha, elimina MAX separados, PV/PM lado a lado, linhas26px ou altura fonte+2, margem8 e apenas magias reais. Lista3familias reutilizada preserva seleção/níveis/nativa. X vermelho vetorial34px com hover/press e Cancel fecha inventário/root e limpa rascunho; KohHome usa mesmoX na saída de status do alojamento. Ícones125% preservados. MiniMap.cs lateral20->30%menorlado, safeArea e exclusão real de botões/joystick/IA, cache e reposicionamento; em tela/layout sem espaço livre reduz excepcionalmente para não cobrir controles; expandido76%preservado. MobileInput/PartyVitalsHud compartilham HideControlsForTowerTransition para elevador/GoUp/GoDown/returnMagic/arrival; cinco inícios ocultam overlay imediatamente e refresh restaura ao terminar.
Validation/StatusCompact/Before,README,syntax-result.json: Roslyn5 nove arquivos0erros, diff-checkPASS. WindowFont16px medidaGDI: ATQ999/999103.36,DEF102.43,HP64.90px/altura19.875, inferior às colunas usuais/linha26. NÃO é compilação Unity nem prova de rasterização/CalcHeight. CLI não disponível; status anuncia conectado mas só ferramenta status exposta; sem compile/Console/preview/Play/build/saves. Graphify local query/update uvtrampoline; agente consultou dependências; CODE_INDEX atualizado. Próxima verificação Editor:5idiomas/nomeslongos/3magias+item; atenção a reservas de rodapé dos painéis pequenos fusão/alojamento, X mouse/touch; minimapa canhoto/75..125/joystick; início/fim/cancelamento transições.

Complemento StatusCompact: grade de magias2colunas quando conteúdo excederia altura; nome+nível com wrap medido. Alojamento painel400/corpo292/talentos296/56 e fusão corpo320/janela320+44talentos reservam rodapés sem sobrepor. Dez arquivos Roslyn0erros/diff-checkPASS; sem compilaçãoUnity/preview. GUIusa640x480 virtual (altura usual>=480); cenários de tela física360px normalmente escalam para480virtuais. Verificar previews all5idiomas/nome24caracteres/3magias+item/999/999 e cantos, além início/fimtransições e mapa; próximos passos de teste preservados em HANDOFF.

## 2026-12-13 — Koh retrato normal/baixa vida/haste
KohStatusFace normal9, lowHP1 quando health*10<=maxHealth*3 após prioridadesstatus/velocidade; haste10 é sentinel separado, sem modificargrid5x2. Novo portrait_koh_haste.png gerado builtinimagegen comreferenciaatlas(bottomright),motionafterimages,transparente; originalgerado em .codex/generated_images/01a2102a-0dfd-7073-9df7-64ed1fe0fa90/exec-6cc1d330-afc9-40a3-b972-449cabe0b49c.png, instalado256bicubic,metaexistenteintacto. Inventory/PartyVitalsHud/FamiliarOrders usamimagemhaste antesatlas;fallbackclampa9Classic/assetfaltante. Atlaspermaneceidêntico. Validation/KohStatusRemap/Before;Roslyn3arquivos0erros,diffPASS. SemcompilaçãoUnity/previewEditor/Play/build/saves;próximo:limiares30%,prioridadesstatus,modoClassic ehaste3telas.

- [needs test] 2026-12-14 — Pacote base ampliado: Kewne Classic/HD, gate/Entrance/UI/HUD/touch/porta protegidos da extracao WebDeferred; X vermelho ja procedural no codigo. 53 blobs gzip DXT movidos com GUID/meta para Resources/BaseGameData (16.125.812 bytes), incluindo Wreath/Weedy/Jorda/Nico/Selfi/Fur/Barry/Guy, variantes equipadas/piscina/Guy ajoelhado/YoungNico, 21 atlas casa1, gato e atlas nativos selecionados do chao/cercas/agua da cidade. Arvores/CatBird/vegetacao e Classic/casa geometria ja Resources. Retratos e compras GeneralStore nao migrados. StreamedTextures le local antes de rede/aliases, preserva decode por partes, budgets/leases e prefetch comprimido; nao pre-carrega todos. Editor53TextAssets PASS, gzip/layout/meta/noDuplicate53 PASS, DiscoverCandidates743 sem essenciais PASS, compilePASS0erros/1aviso anterior CS0414. Validation/BaseGameAssets hashes/listas/Before. SemPlay/build/saves: proximo validar buildWebGL sem requests desses assets e trocaestilo/decode/aparelho. Regeneradores antigos de arte podem recriar blobs StreamingAssets: portar nova saida para BaseGameData preservando meta e lista BaseGameBlobKeys antes de exportar.
- [needs test] 2026-12-14 — Log compacto reserva3linhas fixas +16padding, sobe acima joystick aumentado em vez de reduzir capacidade. GroundItems prompt290->ate480px, titulo wrap/altura medida min36, inset14 e acoes40/gap4; painel cresce com4/5acoes e nome. PreviewEditorisolado564x360 quatroacoes inspecionado semcortes, semPlay/saves; Validation/BaseGameAssets/GroundPreview.cs/ground-preview.png. CompilePASS; proximo conferir mobile125%,canhoto/safeArea e nomeslongos5idiomas, janela fechada e rearm5acoes. Fontes globais continuam parcialmente migradas conforme pendencia anterior.

- [needs test] 2026-12-14 — Nico despertar trava controles: dois conflitos confirmados no fluxo. LoadInterior aguarda PlayWakeUp, NicoHold aguarda escolha/impacto, mas Update retornava em _changingInterior antes HandleTownStory (ate timeout60s; toqueGUI podia avancar fora Update). PickStoryChoice encerra visita sem speaker imediatamente apos callback StartCoroutine; golpe aguardava .32+.15 sem guarda, permitindo saida antecipada concorrente e bloqueio por _wakeUpVisitorLeaving. NicoMorningWake agora permite SOMENTE dialogo deste despertar durante loader; golpe possui _nicoMorningPowPlaying+arriving em try/finally; FinishWakeUpVisit respeita guarda; valida geracao/sala/ator apos waits, evita golpes duplicados e callbacks obsoletos. ClearGenerated limpa guarda. Validation/NicoWakeLock Before/Validate.cs/result147PASS:128combinacoesgate,impacto->Pow,saidaimpedida,duplicado/stale/destruido; Weedy53regressaoPASS. CompilePASS/Console0erros1avisoanteriorCS0414;diff-checkPASS,CODE_INDEXatualizado,GraphifyCLIuvtrampoline. SemPlay/build/saves. Nao foi reproduzida a build especifica do dono: proximo conferir WebGL/touch/teclado fluxo completo casa1/2/3, duasrespostas, cancelar, saidaWeedy e retomada movimento. (Codex)

- [needs test] 2026-12-14 — Base todos residentes/flores e retratos Nico/Weedy/Wreath/Jorda:185arquivos migrados com GUID/meta+hash preservados (53.466.632 bytes):99atlasresidentesHD restantes,45retratosHD,3atlaspage8flores e38PNGsClassic (BaseGameMedia/Portraits/Dialogue/*.png.bytes). TodosresidentesHdArt/Town/Residents agora locais; totalBaseGameData200blobs69.475.898bytes. FloresTownFlowers/WhiteFlower/Rosette eClassicresidentes jaResources. StreamedMedia lePNGlocal antesHTTP/aliases, mesmo cache24/128MiB e decodificadorcompartilhado; Gallery baixa PNGlocal ou recompõeHDlocal. GalleryFileIndex incluiBaseGameMedia, ReimaginedMediaManifest reconheceClassiclocal, WebDeferredResourcePacks protege pastasbase mesmo retratos. MarcadoresHDPNGvazios continuamStreamingapenasparaindice;retratosdemaispersonagens continuamdownload. Editor327checksPASS (200TextAssets,38PNGdecode/catalogo,4rotasproducao/cache semHTTP,3flores),policy/overlayPASS,185hash/metaPASS,gzip/layout200PASS. CompilePASSConsoleatual0erros1CS0414anterior;errotransitorioGalleryFileIndexparenteses corrigido antescompilacaofinal. Validation/BaseResidentsPortraits Before/moved/results/README. CODE_INDEXatualizado;GraphifyCLIuvtrampoline. SemPlay/build/saves. Proximo:buildWebGL verificar semrequestsresidente/retratosselecionados e galerieDownload2estilos;memoria/aparelho nao medida. Regeneradoresarte antigos devem escrever nas novas resources conformependenciaBaseGameAssets. Nao foram inventados retratosClassic ausentes anteriormente (Jorda/Weedy/Wreath mantem fallback existente).

## 2026-12-14 — Revisão performance mobile após embutir residentes/retratos

Auditoria, sem implementação runtime. Documentation/MobileOptimizationAudit.md recebeu revisão datada antes do registro histórico12/12. GetInternal lê/copia TextAsset local antes de TryReserveWork; Pump admite vários locais no mesmo frame, ordem inversa de inserção sem NextPendingIndex. Reservas totais não são limite de tempo por frame. 200blobs69.475.898bytes, maior1.036.212bytes; cache comprimido8MiB limita retenção e Prefetched->DecodeQueue reutiliza a mesma array. Não há evidência de cópia integral de66MiB ou de que todos são decodificados no início. ResidentSpriteView ainda usa AssetMode.Load legado: legacyPinned protege geração atual/anterior; recomendar leases sem destruir sprites compartilhados ativos. Demais candidatos: cancelar fila órfã, apresentação visual fora câmera/cache depth, broadphase cidade; depois PNG/cachetouch. RenderScale, decode fatiado, budgets/prioridades e leases de interiores já implementados, não foram reapresentados como ausentes.

Validation/FluencyReview3/OrphanQueue.cs repetida no Editor parado confirmou ReleaseOwnerPath deixa queued=true/decoding=true/Wanted=false. Objetos inativos, cleanup finally; Console atual0erros/0avisos, compilationFailed=false. Nenhuma nova compilação necessária pois runtime não mudou. Sem Play/build/PlayerPrefs/perfil em celular; custos e ganhos continuam não quantificados. Graphify query falhou uvtrampoline, graph_explorer confirmou fluxo e limites. Próximo experimento no relatório: counters/markers sem logs por frame, rota equivalente fria/quente Android/iPhone30/60FPS e P95/P99/picoRAM, depois corrigir IO local/leases/cancelamento e comparar. Não baixar resolução ou heap arbitrariamente.

## 2026-12-14 — Implementadas cinco prioridades de performance mobile

StreamedTextures passa mobile nativo/WebGL ao caminho assíncrono. Get não copia mais blob base antes da admissão. Um ResourceRequest local por vez, carga/cópia em frames separados, cópia sem decode/upload no mesmo frame, backlog máximo2decodes e ranking de proximidade (registro de posição ao solicitar residentes). Locais não aguardam aliases; com aliases conhecidos foreground remoto mais prioritário pode passar na frente. CancelUnownedWait remove job ainda na fila/Decoding/reserva; compartilhados/legados e jobs ativos preservados, carga local cancelada finaliza sem copiar bytes. Resources.LoadAsync tem custo de integração não medido e upload individual não é preemptível. Sem mudança de arte/resolução/heap.

AssetMode.LoadForOwner agora trata JSON de atlas sem criar pin legado indireto. RetailTownResidentSpriteView desanexa sprites antes de ReleaseOwner, libera ao destruir/trocar banco; entradas RetailResidentBanks/NativeMinigameArt/ArcadeVisitorArtView/TownCharacterSpriteView migradas. Poll de traje na piscina usa caminho configurado sem solicitar atlas. Mobile externo com foco fresco suspende apresentação distante28u+fora frustum, retoma imediatamente em22u ou ao voltar à câmera; checagem de descarte250ms, relógio/clip/locomoção/IA/colisão continuam. Preloads intencionais legados de cutscenes/visitantes ainda respeitam grace period anterior; não afirmar teto rígido256MiB.

ActorVisualBudget compartilha câmera e6planos, arrays fixos/margem4u/fallback visível sem câmera. Residentes/MonsterTurnSpriteView/ActorSpriteDepth/ActorGroundShadow pulam só apresentação fora câmera. Depth cacheia âncora por posição/width/forward/right/interior/layout/array/count/FurnitureDepthVersion; TownInteriorScene invalida na reconstrução/disable/OnValidate; futuras edições in-place devem invalidar. Nenhum shader mudou.

TownCollisionBudget novo partial: paredes consultamHashSet local com predicate estrito antigo; NPCbuckets4u por lote síncrono dos subpassos do jogador, snapshot depois dos empurrões e limpeza nas transições. Tilt/custom footprint enorme fica em fallback. Scripts, moto e slides fora batch usam lista ao vivo, evitando cache obsoleto entre coroutines/teleportes. Listas/buckets reusados após warmup; primeira população maior pode alocar. NPCController expõe apenas bounds conservadores para broadphase, teste preciso não mudou.

Validation/MobilePerformance contém backups pré-tarefa preservando dirty work anterior, implementation.diff/files.json/README. PASS:22145diferenciaiscolisão;52visuais/leases/cache (inclusive suspensão/retomada mobile,0GC em1000consultasfrustum warmed no mesmo frame,0rescans extras25âncoras paradas);19IOlocalreal comLoadAsync/bytes/admissão/cancelamento/prefetch;7gruposownership/rank;23+13+5regressõesStreaming;5prólogo. GPUDepth19306pixels coincide referência desobstruída,9604pixelsrecuperados; estes são testes sintéticos não uma medição do celular. Uma fixture inicial errou DictionaryEntry cast antes de mutar estado; outra escolheu móvel fora da distância necessária para clearance: ambas corrigidas ePASS. Autoreview rejeitou uma repetição por detectarScriptEvalemcurso; depois status parado/localrequestnull/softwarejobnull eVisual52reexecutado isoladamentePASS, sembypass. CompilePASSConsole0erros/1CS0414preexistente emInventory.cs. SemPlay/build/saves/aparelho.

ProfilerMarkers Azure.Streaming.LocalLoad/LocalCopy/DecodeStep/Upload, Azure.Town.CollisionSnapshot/CollisionQuery e counters internos permitem medição sem logs por frame. Próximo: rota equivalente fria/quente Android/iPhone30/60FPS, P95/P99/memória/retenção antes de quantificar ganho. Oportunidades secundáriasPNG/touch não fazem parte das cinco solicitadas. CODE_INDEX536C# regenerado; Graphify query egraphify. falhamuvtrampoline; graph_explorer mapeou dependências porfonte+GRAPH_REPORTantigo. DocumentaçãoUnity6.6LoadAsync/TestPlanesAABB consultada e links noREADME. Documentation/MobileOptimizationAudit.md agora registra implementação e mantém auditoria anterior como histórico.

## 2026-12-14 — Auditoria adicional depois das cinco otimizações

Somente relatório/fixtures, sem runtime. Documentation/MobilePerformanceReview2.md registra5prioridades ainda abertas: StreamImageHDusaGetlegado eprotege retratosgeraçãoatual/anterior foraLRUPNG; PNGLoadImage/baseReadfora scheduler; cachePNGbase recriaLinkedListNode mesmoemhitúltimo maismontagemdechaveHD; boundscontrolssemcache/joystickhiddenstillupdates; hierarchyrescanActorSpriteDepth visível cada4..7frames. Novoculling/cachedepth/collision/leasesresidentes/IOlocal/cancelamento jáfeitos nãoforamrepropostoscomofaltantes. Prewarmfloor2hold semclear/flagsemreset e3cachesGUIclear4096 são candidatoscondicionais, não vazamentoHD eterno (Object.Destroy pode invalidar referência mesmo mantida na lista). Clock suspendido/logwrap não priorizados sembenchmark.

Validation/MobilePerformanceReview2/HdPortraitLifetime.cs passou5checks peloStreamImagereal comsynthetic1px:legacypintrue/owners0/cachePNGclear não removeHD/IsProtectedtrue. PortraitCacheAllocations.cs confirma poridentidade que cachebase trocaLinkedListNode a cadahit e ramocomumlastreutiliza. GC.GetAllocatedBytesForCurrentThread retornou0atécontrolequealoca1000arrays64bytes mantendo-osvivos; contadorinutilizável nesteEditor, portanto anteriorVisualValidation0GC não é prova deausênciadealocação. Corrigido README anterior; demais testessemânticos eGPUcontinuamválidos. Fixtureinicialfalhouporassumircontadorfuncional; depoiscontrole/identidade; ReferenceEquals compileerror corrigido paraobject.ReferenceEquals. Sem quantificar bytes/FPS/RAMreal. ManifestWeedy1024x1536mips≈2MiBDXT/8MiB contabilidadeRGBA, não picoobservado.

Editorparado, Consoleatual0erros1CS0414anterior; semPlay/build/PlayerPrefs/saves. Graphifyqueryuvfalha; graph_explorer leuGRAPH_REPORTantigo efontesatuais, semedits. Nenhum C#Assets mudou, nãofoinecessáriorecompilar/regeneraríndice. Próximo:baseline Android/iPhone30/60FPS comProfiler, proteger speaker/blink aoimplementarleasesretratos e coordenarPNG/HD. Relatóriosepara5prioridades de secundários eexplica validação. Nenhuma otimizaçãonova implementada nestaauditoria.

## 2026-12-14 — Auditoria adicional de performance mobile

Somente análise estática, sem mudança de runtime, Play, build, save ou medição em aparelho. `Documentation/MobilePerformanceReview3.md` registra uma nova oportunidade: `TownPositionOpenCore` continua iterando `_townFacadeDoors` e `_townBuildings` em cada subpasso do movimento, embora paredes e moradores já usem consulta espacial. Se o Profiler confirmar custo, indexar esses elementos estáticos por região, preservando o teste preciso e o fallback para objetos grandes. O snapshot de moradores também é reconstruído uma vez por chamada de movimento; só vale substituí-lo por buckets incrementais se `Azure.Town.CollisionSnapshot` pesar no perfil. `RefreshMobileInput` faz uma leitura `PlayerPrefs.GetInt` para a compra da moto por frame; registrar como micro-otimização condicional, pois os setters do overlay já evitam reconfigurar estados iguais. Graphify MCP estava no commit 70b42df (11/12), e o CLI falhou com erro do uv; evidências foram conferidas no código atual e no CODE_INDEX. Sem estimativa de ganho até perfil P95/P99 em Android/iPhone.

## 2026-12-14 — Auditoria de consistência de quadros

A auditoria estática em `Documentation/FrameConsistencyAudit.md` encontrou três candidatos: (1) `Time.maximumDeltaTime=0.1` limita somente o relógio escalado, enquanto diversas sequências usam `unscaledDeltaTime` e ainda podem pular após hitch; requer separar animações visuais de temporizadores de UI antes de limitar delta. (2) VSync varia por qualidade/plataforma: Very Low/Low=0, Medium–Ultra=1; WebGL usa Low, Standalone Ultra, Android/iPhone Medium. Só o perfil mobile aplica o cap selecionado 30/60; desktop/WebGL deixam o target sem configuração explícita. Medir antes de unificar, pois o navegador pode conduzir o ritmo. (3) aquecimento usa orçamento de 120 materiais examinados e 6 draws por frame, em contagem e não duração; pode ter picos variáveis no título. Nenhuma alteração de runtime/configuração, sem build, Play ou medição física; Graphify CLI falhou no uv e MCP estava atrasado. Próximo passo é capturar CPU/GPU/frame time P50/P95/P99 por plataforma/preset e correlacionar com hitch de carregamento/warm-up, depois decidir mudanças.

## 2026-12-14 — Auditoria de reprodução de vídeos

Revisão estática em `Documentation/VideoPlaybackAudit.md` dos fluxos de abertura (`TowerGameController.Title.cs`), prólogo (`TowerGameController.Prologue.cs` e `TowerGameController.ProloguePreload.cs`), créditos (`TowerGameController.BeldoCredits.cs`), duplo toque (`TowerGameController.VideoInput.cs`) e shell PWA (`Assets/WebGLTemplates/AzureDreamsPWA/ServiceWorker.js`). O título prepara sequência no mesmo `VideoPlayer`, erro/timeout encerra para o menu; prólogo/créditos isolam um player e uma RenderTexture e liberam ambos. Os tempos máximos de preparação são 12s/8s/12s. `ConfigureCinematicAudio` usa saída Direct; DSPTime/skipOnDrop ficam desativados pelo `#if` no WebGL. O service worker cacheia o shell, não vídeos, e deixa Range passar.

O candidato mais forte é `PreloadPrologueAssets`: ainda na fase do anjo, baixa em série os quatro MP4 do prólogo por `UnityWebRequest.Get` completo/DownloadHandlerBuffer (aprox. 13,3 MiB no total, clipe individual maior aprox. 5,7 MiB), ainda que três clipes estejam distantes no fluxo. Limitar a pré-carga pode economizar tráfego e memória temporária, mas o aproveitamento pelo cache HTTP do VideoPlayer não foi medido. Existem 7 filmes/33,0 MiB no disco; não se propõe reencodificação sem perfil de tamanho/qualidade. RenderTextures integrais podem consumir memória GPU; medir antes de mexer, pois a textura explícita do prólogo evita camada nativa obsoleta. Nenhuma alteração de runtime, build, Play ou teste em aparelho nesta auditoria; sem alegação de ganho de FPS ou memória.

- [needs test] 2026-12-14 — Performance do handoff. A grade de 8 unidades em TownCollisionBudget reduz candidatos estáticos por consulta de Koh. As mutações de prédios e móveis invalidam a grade, os obstáculos grandes têm fallback e portas mantêm consulta dinâmica. FramePacing limita a varredura e as submissões por orçamento de CPU de 2 ms, com teto de seis materiais por quadro. Uma submissão individual pode ultrapassar o orçamento. ProloguePreload limita GET especulativo WebGL ao primeiro filme. Leases de retratos, fila PNG e reutilização do cache já presentes ao iniciar. Editor compilou sem erros e com um aviso. Graphify falhou no uv. Pendente medir CPU/GPU, colisões e vídeos em WebGL/mobile. Índice de portas, snapshot incremental de NPCs, cache de compra da moto e ajustes de VSync continuam condicionados a perfil.

- [needs test] 2026-12-14 — Performance complementar. MobileInput usa a compra da Aura Bike em cache, invalidada em gravação da chave, limpeza/restauração de save e inicialização do runtime. InventoryLayout mantém os três caches de medidas/estilos no limite de 4096 entradas e expulsa 512 por ordem de inserção, sem limpar tudo ao atingir o teto. Console da compilação com zero erros e um aviso, diff-check limpo, índice atualizado. Graphify falhou no uv. Próximo passo: medir os efeitos em aparelho e avaliar candidatos restantes de portas, NPCs, pré-carga do andar 2 e cadência de vídeo/VSync com o Profiler.

## 2026-12-14 — Prontidão visual nas transições

- [needs test] 2026-12-14 — Prontidão visual e fluidez: porta/retorno aguardam superfícies HD aplicadas por até 2 s após carga normal, mantendo material local quando falta arte. Prioridade da sala não enfileira todo o manifesto e descarta a próxima especulação de outro destino. Primeira chegada e elevador usam a cobertura existente e o mesmo limite. Elevador antecipa espécies do próximo andar e Beldo; na segunda torre só os dois grupos conhecidos, sem adiantar RNG. Monstros filtram Ready por atlas/máscara. Prólogo limita a espera do nascimento a 2 s e Wreath/Newborn são locais (5.318 bytes, GUIDs preservados). Cópia de download e aplicação de superfície têm marcadores próprios. Unity compilou; seis verificações isoladas de sala/texturas locais e teste do prazo/reset do elevador passaram. Sem Play/saves ou perfil do player. Pendente: validar percurso integral e medir P95/P99/memória em WebGL/mobile frios e quentes, testar falhas/retorno do controle e aferir retratos, acessórios e NPCs ainda sob demanda. Graphify falhou no uv.

## 2026-12-14 — Feedback de cura e uso de itens

- [complete] 2026-12-14 — Feedback de itens: números de cura efetiva de PV (verde) e PM (azul) reutilizam a animação de dano, inclusive curas simultâneas com separação horizontal, Water Crystal e bolas de cura. Log identifica o alvo e detalha deltas de PV/PM máximos, ataque, defesa, nível e sorte quando positivos. Testes isolados no Editor: familiar e Dragon, cura parcial 2 PV/1 PM, PM máximo +1, ATQ +1 e teto 255. Unity compilou com 0 erros e 1 aviso. Sem Play/build/saves. Graphify CLI falhou no uv.

## 2026-12-14 — Quest do mordomo dos Rhodes

- [complete] 2026-12-14 — Quest do mordomo dos Rhodes. AmbientTown chama RhodesButler, com estágios por dia distinto de conversa no calendário StoryDay. Duas primeiras visitas usam a fala original de TOWN.BIN 0x6D0009. Terceira/quarta têm as falas fornecidas, quinta oferece as duas respostas; saudação permanente a partir do dia seguinte. Repetição no mesmo dia mantém a fala; cancelar antes de concluir permite retomar. Saves antigos iniciam na primeira visita. Inglês fornecido e PT-BR novo. Preview isolado no Editor exercitou as fases e os dois callbacks sem gravar save. CompilePASS, Console 0 erros/1 aviso, índice atualizado, Graphify falhou no uv.

## 2026-12-14 — Quest do bibliotecário e memórias de Silverflame

- [complete] 2026-12-14 — Quest do bibliotecário: pedido de Truth Glasses depois da saudação na biblioteca; oferecer/manter aparece só com o item no inventário e a entrega consome um exemplar, salvando o dia. A partir do dia seguinte, a estrela interativa fica na frente +X da estante esquerda (x9.60, y2.40, z15.60, a partir de geometry.json e footprints da cena). Memórias de Silverflame mantêm as 32 entradas fornecidas e usam o diálogo paginado de até 3 linhas. Editor isolado validou escolha, consumo unitário, dia de liberação, textura da estrela e paginação sem perda em quatro larguras. Unity compilou, diff-check limpo, índice atualizado, Graphify falhou no uv. Sem Play/saves, posição em jogo não conferida visualmente.

## 2026-12-14 — Joystick ampliado e cobertura do retorno

- [complete] 2026-12-14 — Joystick acima de 100% cresce para baixo; log compacto usa a arte visível do joystick ampliado em vez do hitbox excedente. City/Tower a 125%, normal e canhoto: centro 210→191,25 e topo da arte 382,5 abaixo do limite anterior 390. Retorno normal à cidade mantém cobertura preta própria desde a troca de área até um quadro após pose e enquadramento na cama; um reset do fade compartilhado não expõe a sala. Se o quarto estiver obstruído, encena a cama e usa a chegada como posição de pé. Beldo mantém a transição especial. Teste isolado verificou retenção da cobertura e início do fade em preto. Unity compilou, diff-check limpo, índice atualizado; Graphify falhou no uv. Sem Play/saves ou verificação visual do retorno integral.

## 2026-12-14 — Clínica, despertar, Aura Bike e casa nível 3

- Clínica, despertar e casa 3. Cena da Cherrl usa o colchão da malha em (14, 0.55, 13.25) e posiciona Nadia ao lado. O diálogo existente do TOWN.BIN 0x661361–0x66157E é apresentado com as escolhas e pode ser retomado via Hush se a visita foi interrompida antes da fala da Nadia. No despertar de Nico, Weedy fica na cabeceira após Yup e sai após Get up. AuraBikeSpriteView pede o atlas HD com lease em ambos os modos, com fallback até Ready. Wreath em (26,13), piso da sala principal, com alternativas restritas à sala. Banho 3 eleva só a apresentação de Koh em 0.55, mantendo a âncora de ordenação. Editor compilou, Console atual 0 erros/1 aviso. Validação isolada: 54 checks Weedy, sequência/duas escolhas da clínica, offset do banho e atlas HD decodificado nos dois estilos. Malhas confirmam topo do colchão Y0.5 e piso Y0. Sem Play/build/saves. Próximo: conferir enquadramento/linha de água e as duas cenas integrais em jogo. Graphify falhou no uv.

- Complemento da clínica: ao chegar ao hospital, Cherrl troca do banco cheril_bed (em pé com Chappy) para cheril_recovery, cuja pose sentada é mostrada sobre o colchão a Y0.55. Os bancos Classic e HD existem e o banco HD inclui a pose de repouso. Revisão estática e diff-check; sem compilação ou preview de cena nesta alteração.

## 2026-12-14 — Memórias e revisão da cidade

- Memórias e revisão da cidade. LibraryMemoir tem 32 entradas em cada idioma (EN/PT-BR/ES/DE/FR); o livro usa o prompt de história sem adquirir o estado genérico de objeto. Fechar limpa texto e libera TownDialogue legado. Prompt duplo usa metades iguais quando cabe na área, com rolagem para texto longo. Selfi vai à porta dos Rhodes após o diálogo do ovo e fica ausente pelo dia gravado. CherrlFacade compartilha sete bindings HD da janela no Classic; bancos Cherrl/Nadia/tia/vovô da piscina ignoram sombra de nuvem e sombreado volumétrico. Jorda foi afastado em .35u. Koh swimsuit usa apoios medidos em 85 cels; swimming restaura a folha HD integral do projeto e deixa a linha d'água recortar a silhueta. Rio HD amostra a água em coordenadas do mundo com repetição espelhada; colisor da fonte exclui bacia e jato de água, conserva os triângulos sólidos; entrar na água externa dispara WaterStep, efeito sintetizado novo. Recompilação Unity sem erros (1 aviso). Editor isolado passou 5 idiomas/paginação/liberação de controle, colisor sólido/consulta da água, áudio importado, bindings Classic e shaders sem erros. Diff-check passou; índice atualizado, Graphify falhou no uv. Sem Play/build/saves. Próximo: ver saída inteira da Selfi, enquadramento e sombras dos moradores, Jorda, bordas do rio e entrada/splash em fonte/rio/lago numa partida; não houve captura visual destes percursos.

## 2026-12-14 — Fonte, apoio do traje e rostos

- Entrada da fonte, passos molhados e apoio da roupa de piscina. A malha real tem plataforma Y1 e aro Y1.5; o movimento de Koh agora aceita o degrau local e a sondagem de piso inclui o topo do aro. Pedestal e demais obstáculos mantêm colisão. Respingos repetem por distância efetivamente percorrida na água, param em repouso e preservam o respingo de entrada. Apoio do traje projetado através do billboard no mundo, com margem 0.035 sobre o piso. Cherrl (bancos normais) e Nadia recebem preenchimento seletivo dos meios-tons quentes na região do rosto, além dos ajustes de sombra anteriores. Unity compilou; teste isolado MoveInTown atravessou a malha real sul→bacia→sul, cadência repetiu e ficou estável em repouso, 32 poses estáticas do traje passaram nos dois estilos e em dois ângulos de câmera, shader sem erro. Próximo: conferir em partida os outros lados da fonte, som audível no rio/lago, caminhada no deck e aparência dos rostos. Sem Play/build/saves.
`n## 2026-12-14 — Áudio da piscina e passos na água
- [needs test] 2026-12-14 — Áudio de água: poolsplash.mp3 importado como PoolSplash e disparado na primeira iteração de PlayPoolSlideSplash, usada no pouso real do escorregador e do mergulho. A caminhada usa footstepsinwater.wav no recurso WaterStep, com os disparos existentes de entrada e distância. Hashes das duas cópias idênticos às fontes. Unity compilou sem erros e os dois clipes decodificaram em ambos os estilos no Editor. Sem Play/saves. Próximo: ouvir a mixagem e o sincronismo em partida.

## 2026-12-14 — Aura Bike HD embutida
- [needs test] 2026-12-14 — Aura Bike sempre HD. Folha aprovada 2048×4096 importada como Texture2D e layout preservado em Resources/BaseGameData/Town/AuraBike. Blob antigo arquivado com meta em Validation/AuraBikeBase/Before e entrada removida do manifesto HD. A view usa o atlas local desde o primeiro sprite em ambos os estilos, sem fallback, mantendo a velocidade do booster. Editor validou 32 quadros, primeiro sprite e proteção da extração WebGL. Compile sem erros, sem Play/build/saves. Próximo: smoke test em uma build WebGL.
2026-12-14 — SelfiStory encerra a cena do ovo ocultando Ghosh primeiro. Selfi então vira de costas para Koh no mesmo lugar por 0,35 s e desaparece até o dia seguinte. Rotina exercitada em objeto isolado no Editor. Compilação passou.


## 2026-12-14 — Confirmação de sobrescrita de save

- A confirmação do checkpoint agora usa caixa central maior, largura limitada à tela, pergunta com quebra automática e altura medida, além de botões mais altos com espaçamento. Texto com duas linhas deixa de ser cortado. Ver TowerGameController.Checkpoints.cs. Revisão estática e diff-check limpo; sem executar Play ou fazer captura visual.

2026-12-14 — Cherrl HD: escala uniforme e pivôs por quadro calibrados com a silhueta alfa dos cinco atlas locais em repouso e caminhada, inclusive poses sentadas da clínica. 95 quadros abrangidos. O desvio de altura em relação à pose de referência chegava a 14 pixels no banco de recuperação. Cinco JSON importados no Editor, Console sem erros, sem teste da cena integral.
2026-12-14 — Armazém: HomeStorage mede os nomes nas duas colunas, reserva espaço para Dar, ícones e instruções e ajusta a quantidade por página. Compilação passou. Medição isolada com WindowFont em 640 e 1016 unidades confirmou espaço entre paginação e rodapé. Sem teste em partida.
2026-12-14 — Monster Hut centralizada conforme dimensões atuais da tela, linhas medidas e maiores. X de status desenhado diretamente nas coordenadas do botão, evitando rotação da matriz que deslocava sua arte. Conferência visual e compilação pendentes.
2026-12-14 — Fusão no alojamento ampliada até 600px, linhas38px, detalhes em formulário com scrollbar e botões fixos34px em linha única. Entrada no rio/lago/fonte usa PoolSplash, caminhada WaterStep. Compilação passou, diff-check limpo. Conferência visual e áudio em partida pendentes.

## 2026-12-14 — Flicker na porta do banheiro da casa nível 1

Na malha capturada de `Interior_01_koh_house_1`, quatro triângulos da superfície 3 (`page_22_clut_29192`, triângulos 142–145) ocupavam exatamente o mesmo plano e área da peça de porta na superfície 6 (`page_149_clut_28800`): x=23, z=13–14, y=0–2 no espaço fonte. Isso causava z-fighting conforme a câmera se movia. `TownInteriorScene.RemoveKohHouseBathroomDoorBacking` remove somente esses triângulos de parede antes do espelhamento da casa 1 e verifica a identidade dos materiais; a porta e os outros elementos permanecem. Validação estática confirmou os índices exatos removidos; Unity MCP recompile passou, Console: 0 erros/1 aviso; `git diff --check` limpo. Graphify falhou com `uv trampoline failed to canonicalize script path`. Não foi usado Play Mode; falta confirmar visualmente no Editor parado.


## 2026-12-14 — Toques durante diálogo no prólogo

MobileTouchGestures.Tick(false) ainda reivindicava toques com pequeno deslocamento, embora gestos estivessem desativados em menus e diálogos. Isso ativava SuppressTap e descartava o toque de liberação que a interface IMGUI usa nas escolhas e no avanço do diálogo de Jorda. Agora o gesto só reivindica o toque quando `enabled` é verdadeiro. Unity MCP recompile retornou `up_to_date`; Console atual: sem falha de compilação, 0 erros e 1 aviso. Graphify indisponível (uv trampoline). Não conduzi Play/Simulator nem usei saves. Próximo: retestar no Device Simulator a conversa de Jorda, escolhas Sim/Não, Repita e avanço de falas por toque.
2026-12-14 — Correção solicitada do áudio: WaterStep na entrada e caminhada de rio/lago/fonte. PoolSplash restrito ao escorregador, flag desativa áudio dessa rotina visual no mergulho de Vivian.

## 2026-12-14 — Picket dourado raro

Adicionado um Picket dourado extra com uma rolagem por entrada de andar na primeira torre, 1/200 por andar com monstros aleatórios, excluindo 1, 2 e 40; a torre 2 e o Picket azul da missão não são alterados. Usa nível igual ao andar, mantém o movimento acelerado do Picket, mas a variante dourada nunca tenta roubar. Ao ser derrotado como Picket, usa tabela exclusiva de 100 resultados: 0–39 moeda de 5.000 G (param 50, flags 10); 40–49 Roche Fruit (fruta 7); 50–59 Archmage Wand (wand 11); 60–69 Dark Sword (espada 9); 70–79 Holy Sword (espada 10); 80–89 Gold Sword (espada 1); 90–99 Trained Wand (wand 2). Equipamentos usam o criador normal de equipamento da torre.

Arquivos: `Assets/AzureDreams/Scripts/TowerGameController.cs` (flag da variante), `TowerGameController.Floor.cs` (rolagem/spawn gerenciado e legado e drop), `TowerGameController.EnemyTheft.cs` (sem roubo), `TowerGameController.Movement.cs` (recompensa na derrota), `MonsterTurnSpriteView.cs` (tint dourado multiplicativo no SpriteRenderer; aplica após a paleta e funciona nos quadros Classic e HD sem duplicar atlas). A rota legada, que não possui grade de itens, concede o resultado diretamente à bolsa/loot; a rota gerenciada deixa item/coin coletável no chão.

Validação: Unity `recompile` concluído sem erros; contrato isolado passou para chance/exclusões/nível/roubo/faixas de recompensa/tint. Não executei Play Mode nem build. O Graphify foi consultado, mas falhou com `uv trampoline failed to canonicalize script path`. O tint é uma modulação geral, não uma recoloração por máscara de partes do corpo; falta revisão visual no Editor parado em Classic e Reimagined.

## 2026-12-14 — Mia glasses input lock
TownEventController.OnObjectInteracted entered TownDialogue for mia_glasses even though RecordMiaGlassesPickup only removes the object and posts a log message. Excluded this pickup from generic dialogue acquisition using shared internal ID, independent of event subscription order. Unity compiled without errors. Isolated inactive Editor objects passed: glasses preserves TownIdle, guild sign still opens TownDialogue. First fixture incorrectly assumed default state Idle (actual Boot); corrected explicit initialization and reran successfully. No Play/build/saves or complete quest traversal. Graphify unavailable (uv trampoline); CODE_INDEX regenerated; diff-check passed.

## 2026-12-14 — Tonka prompt clipping follow-up
DrawCarpenter measured only the purchase confirmation. Normal project prompt and pending-work notice still used a fixed 50px rectangle, lot prompt 52px. All three now reserve CachedTextHeight +16px and project/lot rows start after the measured block. Unity compilation passed; no gameplay or visual screenshot validation. No new methods or classes. Graphify query failed uv trampoline. Next: visual check narrow screen and five projects/all languages.

## 2026-12-14 — Selfi U-Boat cinematic pursuit
SelfiUBoatChase starts with TowerMusicCue; spawn prefers two cells behind tower facing with existing valid-cell fallback. Opening two-cell run retained, then automatic48-cell escape with UBoat following each vacated tile and focus tracking Koh; no Waiting/free-control/return-to-start gate. Bounded DFS seeks continuous unoccupied walkable route; if map cannot supply requested length within20000 nodes, longest safe prefix leads directly to rescue rather than locking scene. Busy guard released in finally. Selfi cue starts on visible arrival; strike has forward lunge/Hit SFX before knockback/removal and existing dialogue. No dedicated attack clip exists in selfy_equipped (idle/walk only), so lunge is staged motion, not newly drawn attack. User-directed50 distance/timing, not claimed decoded original opcodes. Unity compiled0errors; diff-check passed; CODE_INDEX rebuilt; Graphify query fails uv trampoline. No full cinematic/route/GPU/Play/build/saves validation; next isolated floor2 route preview and full owner traversal.

## 2026-12-14 — Scripted running and Mia pool walk
HaltKohWalkDuringDialogue now preserves locomotion while UBoat beat or pool choreography owns it; pursuit already passes running=true but generic dialogue halt reset it. PoolEvents MiaBesideKoh uses perpendicular -Z offset, horizontal +X walk (screen-left for interior camera), explicit Koh facing before movement, shared interpolation/clock for both actors and idle facing left at end. Removed detached Mia walk coroutine to prevent final facing race. Unity compiled0errors, Console0errors1existingwarning; diff-check passed. No Play/build/saves or complete GPU scene validation. Graphify uv query failure. Next owner scene traversal: run throughout chase, Mia/Koh left-facing alongside after change.

## 2026-12-14 — Mia pool black scene investigation (partial)
Camera.UpdateTownKewne excludes InRestoredPool+MiaPoolDate, restoring normal follower gate after event. PoolOutfitWalkLeg keeps NPCController enabled; generic PlayStoryWalk disabled it and triggered CancelDialogue. Clothing change hides only presentation renderers with original enable flags restored in finally, never deactivates NPC GameObject. Unity compiled0errors/Console0errors1existingwarning/diff-checkPASS; CODE_INDEX regenerated. Black scene itself NOT reproduced or root-caused. Read-only graph_explorer confirms callback touches no camera/fade/interior; Graphify CLI fails uv and GRAPH_REPORT stale2026-11-30. No claim that avoiding OnDisable fixes black world geometry. Editor was stopped when inspected, scene runtime unavailable. Next: reproduce safely in isolated pool preview and record before/after clothing callback fadeToBlack/doorCovering, room active/enabled+MeshRenderer.enabled/materials, camera mask/transform and shaders. No Play/build/saves. Trivial inactive fixture was cleanup-only, not event verification.

## 2026-12-14 — Pool black world ROOT CAUSE found
Read-only live Editor inspection during reproduction: room enabled/active, MeshRenderer enabled20materials/boundsnormal, camera mask-1 but cameraY-121.92/playerY-127.45/MiaGhoshY-128. Native grid x18..24,z12..14 returns -128 void; deckz15/16 returns1. Previous choreography used kohStart.z13.5 and Mia offset-1 into void; RetailTownActorPosition ignored ground override. Fixed pool-specific changing-room recess sentinel to deck1 in RetailTownActorPosition (x18..24.5,z12..15 only), and route aligns Koh to deckz>=15 before horizontal +X; Mia parallel lane+Z (>=16). Mia return position also decklane. Five read-only production position calls validated male/female recess and Koh/Mia/Ghosh deckpositions y1. Compile0errors Console0errors1existingwarning/diffPASS. Did not mutate or drive owner gameplay; currently buried actors need fresh event/restart, no live reposition applied. Full scene visual retest pending. Prior OnDisable changes were not cause; this supersedes black-scene unknown notes.

## 2026-12-14 — Touch choices, race/casino text and race skip
MobileListDrag blocks clicks only after a scroll viewport claims the gesture; recovers a held touch when begin event missed. Previously any12px motion blocked choices even outside lists. Inactive Editor reflection validation passed nonlist30px drift vs claimed-list drag; no saves. Race HUD row44/wider360 and skip hint/progress; hold mapped lift3s advances deterministic simulation through normal Tick to existing FinishNyuelRace results (max31000ticks, existing sim limit30000), no invented winner. Casino measured wrapped panel/hint heights stacked separately, width<=520. Compile0errors/diffPASS/index updated; visual and actual touch/device/full race not tested. No Play/build/saves. Root touch report not reproduced end-to-end, so test real dialog selection after joystick use; other suppression paths remain candidates. Graphify uv failure.

## 2026-12-14 — Race countdown and jump control
Racetrack countdown width up to320/minheight76, grows with measured localized body text plus padding. Cancel mapped action now drives JumpPressed and no longer Back; Attack no longer jumps. Help uses actual cancel binding and removes back hint; cancel outside countdown/racing retains menu behavior. Unity compiled0errors, diff-checkPASS; no Play/build/visual or device test. Graphify uv failure.

## 2026-12-14 — Race bag jump / cancel reverse
TickNyuelRace JumpPressed now inventoryAction (touch bag), cancel restores Back and BackPressed. Help shows actual inventory binding for jump and cancel for reverse. Race handler consumes input before inventory opening. Compile checked; no gameplay/device test. Graphify uv failure.

## 2026-12-14 — Janelas dos minijogos legíveis
Arcade.cs (toupeira e rebatidas): HUD até480px com título/pontuação medidos por texto e padding; contagem até340px/min88px; resultados até480px/min300px, parágrafos medidos e botões44px em formulário com rolagem quando necessário. Bowling.cs: menus até560px,340px/420px de altura limitada à tela com scroll existente, título wrap e escolhas44px; HUD até500px com pontuação/ação medidas e reserva independente para indicador de efeito. Nenhuma regra de jogo alterada. Unity MCP recompile completed/failed=false/errors=[], diff-check limpo. Sem Play, saves ou validação visual integral; conferir idiomas e telas estreitas no Simulator. Graphify CLI falhou uv trampoline; índice consultado.

## 2026-12-14 — Confirmar/cancelar nos arcades
Toupeira e rebatidas agora usam _interact (Confirmar/OK) para a martelada/rebatida, inclusive dicas e explicação do atendente. Arcade.cs mantém a rota de entrada sob sua responsabilidade durante o prompt Parar de jogar, pausa a partida e aguarda soltar Cancelar/Confirmar antes de navegar/confirmar. Isso impede reutilizar a pressão que abriu a pergunta para fechá-la e evita cair nos demais handlers da cidade. Cancelar na pergunta retorna à partida; selecionar Parar encerra normalmente; Cancelar nos resultados continua saindo. ResetArcade limpa a guarda. Unity MCP recompile completed sem erros, diff-check limpo; Console atual 0 erros/1 aviso. Sem Play, saves ou teste físico de toque. Próximo: conferir press/release Cancelar, Continuar e Parar via touch e teclado no Simulator. Graphify falhou uv trampoline.

## 2026-12-14 — Cherrl: mesa/vasos e rota dos bonecos
InteriorColliders: tampo s33/34 geometry.json mede X15..18 Z13..15 Y.7500032; substitui retângulo15.1..17.4/13.1..15.4 deslocado e marca obstáculo baixo na altura do tampo. Bases dos vasos s38/39 em18.140608..18.859392/Z13.140608..13.859392 e9.140608..9.859392/Z16.140608..16.859392 agora bloqueiam; gabinete24/25 alinhadoX14..16Z11..12. Validation/CherrlHouseRoute/geometry-check.json confere malha/retângulo e remoção da extensão fantasma ao sul. Sala deve recarregar para aplicar volumes.
RetailResidentBanks.CherrlWearsNurseOutfit agora exige estágio10..12 ou100+flag4605; antes >=10 incluía13/14 (casa/bonecos) se flag residual. Rejeitar enfermagem limpaflag; HomeDream/Mascot reaplicamcheril_bed, e retratos7/8 fora rota nurse voltam0. Normal0 inspecionado na fonte Accepted e Classic: xale/Chappy, sem touca.
WakeUp permite seleção da Cherrl concluída mesmo sem flag nurse; CherrlWakeUpStory usa apenas3saudações originais com retrato0 nessa rota. Fonte real TOWN/TOWN.BIN e ../Validation/cherrl-retail-text-runs.json: comuns0x417E98..0x417FFF; novo bloco0x418010, texto hospital0x418037+. Importante: NÃO foi confirmado o branch original sem enfermagem na tabela nativa; terminar após saudação é adaptação conservadora com falas originais, não afirmação de reprodução completa. Graph_explorer leu bytes reais, não encontrou teste4605 no intervalo; não misturar falas anteriores da Selfi/loja.
Unity MCP recompilou completed/failed=false/errors[]; diff-check limpo; índice regenerado. Editor estava emPlay; não controlado nem alterados saves. Console após hotreload tinha1erro IndexOutOfRange em RetailTownResidentSpriteView.PresentFrame:367 e30avisos; inspeções somente leitura posteriores não encontraram direction/frame fora arrays nos atores ativos; não foi reproduzida/solucionada essa exceção nesta tarefa. Sem validação visual/isolada dos volumes ou fluxo completo. Próximo: reiniciar Play/reentrar casa para avaliar colisões, rota14/100 semflag ou flag residual, despertar/nurse; rastrear tabela original de seleção do segundo bloco se exigir fidelidade integral.

## 2026-12-14 — Ghosh nas rosas da Vivian / Cherrl mini Koh
Vivian: agradecimento duplo(stage9) aciona PlayVivianRoseScene. Ghosh usa idvivian_roses_ghosh que herdava placeholder porque prefabId difere de id. TryTownStory agora roteia esse convidado para retomar cena incompleta ou fala de despedida já existente+saída. Update segura controle durante entrada/falas; Cancelar nas páginas únicas avança continuação em vez de CloseStoryPrompt descartar callbacks/deixar ator solto. Não foram inventadas falas; sequência rosas existente preservada.
Cherrl rota caseira/bonecos: HomeDream/Mascot/Memories/CompletedHome e saudação de despertar não-nurse passam expressão5 (agulha+miniKoh), ClassicRetail5 inspecionado. HD usava alias3 vazio por falta5; instalados2quadros existentes de ../_Redesigned assets/Portraits/Faithful/Cherrl_variant5_frame0/1.png,1024RGBA, PNGs integrais preservados (169491bytes cada)+DXT5gzip240654bytescada. Encode EditorUtility.CompressTexture em textura temporária sem tocar atores, saída validada1.048.576bytesDXT5 porquadro. hd_streamed/media_overlay recebem somente2entradas. ResolveMedia real confirmouRetail5frame0/1->Cherrl_variant5correto. Validation/CherrlMascotPortrait contém staging/installed.json ehashes. Fonte existente é mais suave que outros retratos redesenhados; não foi criada arte nova.
Uma tentativa inicial de conversãoPython falhou numpy ausente/PermissionError em.agent-python; nenhuma instalação de pacote feita. Revisãoautomática rejeitou criarPNGplaceholdervazio; alternativa aprovada produziu stagingvalidado e copiou PNGsintegralmente apenas para destinos comprovadamente inexistentes, semsobrescrever fontes. Novosmeta foram gerados peloEditor.
Unity recompilou semerros; Consoleatual0erros1aviso, diff-check limpo, índice atualizado;GraphifyCLIuvfalha. EditorPlay não controlado; semsaves/build ou teste integral das cenas. Próximo: reiniciar cenaVivian, confirmar as duas respostas, Cancelar páginas e saídaGhosh; conferirMiniKoh emcasa/despertar eClasssic/Redesigned.

## 2026-12-14 — Aviso de falha de streaming legível
Screenshot com mensagem cortada e botão preto: StreamFailureNotice.cs usava painel78px/texto38/botão28 e GUIStyle.none como estilo de texto. Agora janela até440px, bordaHUD, inset12, gap12, mensagem e botão com alturas medidas+padding/min44, texto branco do HUD e mesmo tratamento pointerhover/press do inventário. RetryFailedWanted preservado. CompileUnityPASS, diff-checkPASS; nenhuma ação de gameplay/save/build. Inspeção readonly apósrecompile não encontrou entradaFailed ativa; portanto causa da falha de download do screenshot não foi diagnosticada nem declarada resolvida. Sem captura visual/Simulator; conferir aviso em telas estreitas e5idiomas.

## 2026-12-15 — Janelas do ato de comédia
Theater.cs DrawTheaterAct: altura da janela passa a medir fala real com _dialogueTextStyle, respiro16, bordas12 e rodapé24; reserva independente para timer e duas escolhas. Escolhas têm fonte20/wrap, altura medida min48 e gap12, com botõesHUD emvez25pxCrispButton. Remove prefixesfixos×/○; mantém hints dos inputs efetivamente mapeados. Contador de pancadas também medido min40. Painel cresce para cima até80%daaltura; textos excepcionais continuam acessíveis pelo DrawDialogueText/rolagem existente. Nenhuma fala/timing/regra da comédia alterada, comentário documental dos controlesPS1preservado.
Graphifyqueryfalhouuvtrampoline; índiceconsultado. Roslyn SDKsyntax0erros, diff-checkPASS. UnityCLIausente eMCPstatussemEditorPipelinealcancável; NÃO compiladoUnity/Console nempreview/Play/build/saves. Próximo: recompilar e conferir falasmaislongas, escolhas5idiomas/controleskeyboardgamepadmobile e janelaresultados noSimulator.

## 2026-12-15 — Água/árvores/residentes no pacote padrão (auditoria complementar)
115atlasresidentesHD jáestavam emResources/BaseGameData com115chaves registradas e0blobs emStreamingAssets/Town/Residents. ÁrvoresnaturaisTreeBark/TreeLeaves/BushAndTiered/placements eClassicresidentes jáResources. Identificados ainda5blobsnomeadosporhash:4atlasárvorespage12clut32388/32389TownMin/TownMax/Construction e1águapage44clut32390TownMax. MigradoscomGUIDparaBaseGameData/Town/BuildingExteriors/*.bytes, TextScriptImporter,5chavesemStreamedTextures. Total766372bytescomprimidos;fontes/GUID/manifestaDG/layoutpreservados, semreamostragem. ÁguaTownMin9fa964...jábase.
WebDeferredResourcePacks.IsBaseGameAsset protegeTown/Residents,Vegetation,Critters e páginasnativas12clut3238/44clut3239,comdependências. Exportadorgenérico build_streamed_hd_art.dest_for respeitaBaseGameData jáexistente e Info mantémchavecanônica; installerresident_new_poses lê/escrevebancobasequando presente,evitandoressuscitarstreamnessesfluxos. Outrosgeradoresantigos específicos continuamdevendorespeitarbaseconformenotasexistentes; nãoforamauditadostodos.
Validation/TownBasePackage/moved.json/validation.json: hashes/gzipcadeiasDXT1/DXT5/mips/todos5importers/115residentesregistrados/semduplicatasStreaming/dest_for5PASS. Metaguidpreservado,importeradaptaDefault->TextScriptImporter. A primeiraassertivadetamanho tratoucampomipsboolcomocontagem; verificaçãofoicorrigidapracadeiainteira,nãoalteroudados. PythonAST2scriptsPASS, Roslynsintaxe2C#0erros,diffPASS,indiceatualizado;GraphifyCLIuvfalha. UnityMCPsemEditor/CLIausente: semrecompile/Console/buildWebGL/Play/saves. Carregamentolocalcontinuaassíncrono,sobdemanda/budgets/leases existentes; nãoforçadotudoemRAM. Próximo: EditorvalidarTextAsset/GetForOwner ebuildWebGLNetworksemrequests5atlas/residentes/árvores,2estilos/cidadeMinMax.

## 2026-12-15 — Auditoria adicional de performance (Codex)

Relatório em Documentation/PerformanceReview20261215.md. Fontes atuais confirmam recomputação de revelação/upload do minimapa em áreas já conhecidas, cálculo de linha de visão dos inimigos por Repaint e Get/SetPropertyBlock por peça visível em LateUpdate. Propostas incluem invalidação de terreno e coordenação com escritores externos dos blocos; não foram implementadas. Índice de portas e snapshot incremental de NPCs permanecem condicionais ao perfil. Conferidos como já implementados: repouso/cache touch, leases/fila PNG, invalidação de hierarquia, cache compra moto e expulsão parcial GUI. Sem runtime/arte/config alterado, Play/build/saves ou métricas de ganho. Graphify CLI falhou uvtrampoline; índice e fontes atuais consultados. Unity status não encontrou Editor/Pipeline, sem compilação/Console nesta auditoria documental. Próximo experimento: instrumentar minimapa e propriedades; medir CPU/GPU/GC/P95/P99 em aparelho frio/quente antes de mudar arquitetura.

## 2026-12-15 — Otimizações da auditoria de performance (Codex)

Implementação em TowerGameController.MinimapBudget.cs e MiniMap.cs: células/salas processadas retidas até invalidação; upload só se algum pixel novo foi revelado. LOS por célula alvo e origem, com invalidação de paredes, reservas de NPC, mudanças de altura e estado/geometria do portão. Mutadores de _walls/_npcCells nas partials passam por wrappers; terreno invalida antes da atualização. As regras de visão, pulso/câmera, armadilhas e mapas integrais continuam nos caminhos existentes.

ActorSpriteDepth.Properties.cs e LateUpdate usam cache de entradas por SpriteRenderer e revisão compartilhada do MaterialPropertyBlock. Escritores de atlas/paleta/cor/água e sombras notificam revisão; estados externos não são substituídos por um bloco antigo. Múltiplos donos do mesmo renderer e reinicialização sem domain reload têm contagem e epoch. ZWrite e shaders intactos. Frames animados/movimento/flash/água/material ainda atualizam quando mudam.

TownCollisionBudget compara bounds reais em todo início de lote síncrono, conserva membros iguais e atualiza/remova só os alterados/desativados/removidos. Não elimina a varredura NPC: preserva teleportes/escritas diretas no mesmo quadro. TownDoorCollisionBudget indexa bounds conservadores de TownHouseDoor antes do lote; testes precisos mantêm passabilidade viva e fallback linear fora do lote/raios não usuais/geometria grande. Contadores e ProfilerMarkers novos não emitem logs por quadro.

Validation/Performance15 guarda Before, diff próprio, lista de32arquivos, sintaxe e harnesses reproduzíveis. C# real de colisão contra linear:10.000comparações PASS,55.828reinserções NPC evitadas no cenário sintético; repetição sem alteração não reindexa. Portas grandes/abertura/dimensão/destruição PASS. Propriedades reais igualdade/revisão externa/múltiplos donos/remoção/readição/reset PASS. Minimapa extrai os métodos reais de revelação/passagem/LOS, valida revisitas sem busca/upload,100hits, paredes/NPC/porta/origem, sala managed liberada e mapa integral PASS. Tipos Unity/Texture2D são stubs, não teste gráfico. Python modelo complementar PASS. Roslyn sintaxe32arquivos0erros, diff-checkPASS, índice atualizado544C#. Graphify query e atualização falharam uvtrampoline. Status oficial não encontrou Editor/Pipeline; CLI ausente. Sem compilação integral Unity, Console, Play, build, saves, GPU ou medição de FPS/P95/P99/RAM em aparelho. Próximo: recompilar no Editor, validar oclusão e transições de atlas/mapa/portas e medir perfil frio/quente30/60FPS. Relatório Documentation/PerformanceReview20261215.md atualizado.

## 2026-12-15 — Caminhada tranquila da torre -15% (Codex)

Movement.cs QuietStepFactor=.5/.85 para reduzir a velocidade real em15%, aumentando a duração inversamente (.08→.0941176s com turnDuration padrão .16). Apenas ramo _quickTowerStep; RunStepFactor=.35 e duração de combate intactos. Matemática .85 conferida, diff-checkPASS. Graphify query falhou uv. Editor/Pipeline sem conexão nesta sessão; sem compilação Unity/Play/build/saves ou medição em partida. Ajuste numérico simples, sem teste novo nem alteração de métodos/índice.

## 2026-12-15 — Teatro e arquivamento após auditoria (Codex)

RetailTownResidentSpriteView.TheaterCostume aplica paleta porNPC na dança Vivian, dados UV do quadro e máscara amarelo/oliva abaixo da cabeça; quatro chaves/bancos intactos. Shader ActorSpriteDepth e AzureHdBodyHue incluem modo opt-in Classic/HD; trocaHD reaplica bloco notificado para cachedepth. Dourado/vermelho/azul/verde são distribuição adaptada, não prova de ordem original: construtores TOWN offsets4e5c0/4e628/4e690/4e6f8/tabelas800d6ae4/800d6aec/CLUT+4 iguais. Preview CPU DXTinspecionado e pixelscabeça0alterados, sintaxe4C#0erros/diffPASS. Editor/Pipeline ausente, semshadercompile/GPUpartidacompleta. Validation/TheaterDancerColors Before/README/preview/syntax. CincoCommunityPNG fora manifesto movidos com meta preservado/hash para ../Old Files/Build unused 2026-12-15. Comando parou ao chegarZIP por meta ausente; ZIP e.meta estavam ambos ausentes, não recuperados nem declarados movidos. moved.json descreve5arquivos. Relatório BuildInclusionAudit20261215 corrigido para manterdançarinas, semprometer1.56MiB economia. Índice545C#,GraphifyCLIuvfalha. SemPlay/build/saves.

## 2026-12-15 — Auditoria performance adicional após caches (Codex)

Documentation/PerformanceReview20261215Additional.md registra três oportunidades atuais: VisibleBodyHeight mede por GetPixels32 de atlas inteiro ou Blit fullatlas/ReadPixels síncrono, cache porinstância reiniciadoAwake; ciclo de suspensão/retomada pode repetir. Proposta metadados offline porquadro e PPU/escala runtime. ReleaseOwner/ReleaseOwnerPath chamam TrimLoadedToBudget que inicia scan global de donos, repetível porliberação; propor cleanup/trim emlote mantendo release/cancelamento imediato/admissão segura. CrispStyles e CrispButtonTextStyles têm dicionários estáticos semteto/remoção, podem reterGUIStyles derivados que InventoryLayout expulsa; propor limiteLRU ou estilosestáveis. Achados confirmados emfontes, impacto não medido; não afirmar vazamento infinito. Menores: ticktotal deSequence precomputável; floorTwoArtHold antigo explicitamente não nova descoberta. Nenhum runtime/arte/config alterado nesta auditoria, semPlay/build/saves/perfil, Editorindisponível, Graphifyqueryuvfalha. Próximo: medir readbackprimeiravisita, scansportrocasala e contagemestilos comresoluções/idiomas, então implementar sobpedido.


## 2026-12-15 — Três prioridades adicionais de performance

`RetailTownResidentSpriteView.VisibleBodyHeight` usa top opaco por cel (`frameOpaqueTopPixels`, alpha>16, coordenada bottom-up top+1), pivô/PPU/escala atuais e valida tamanho da tabela/altura da cel. Removida cópia síncrona atlas GetPixels32/Blit/ReadPixels; bancos customizados sem metadata usam estimativa local estável42px. Ferramenta offline `Tools/build_resident_visible_heights.py` e seus resultados em Validation/PerformanceAdditional/Height; reexecutar após regenerar arte/layout.

`StreamedTextures` agrupa trim de ReleaseOwner/Path no Pump no máximo uma vez/quadro; remoção da lease/cancelamento de espera órfã continuam imediatos. PruneDestroyedOwners evita passes repetidos no mesmo quadro sob orçamento; admissão/trim sob pressão força limpeza viva. Reset zera pendência/frame/counters. OwnerPrunePasses/ReleaseTrimPasses para perfil. `CrispStyleCache` partial nova limita CrispStyles4096/lote512 e CrispButtonTextStyles1024/lote128, promoção LRU sem desalocar os estilos restantes.

Validation/PerformanceAdditional: produção cache + scheduler/guarda extraídos10.008checksPASS; métodos produção lease/prune/trim13PASS; método altura9PASS; sintaxe4scripts0erros; sourcecontracts/diff-checkPASS. Harnesses usam stubs/.NET, não ConsoleUnity. Editor/Pipeline não acessível, CLI ausente, Graphify query/update falhou uvtrampoline. Nenhum Play/build/save/perfil ou ganhoFPS medido. Próximo: compilar/ConsoleUnity, conferir piscina/prólogo/trocaClassicHD e P95P99/GC/memória em aparelho, especialmente primeira visita/troca de sala/menus repetidos.


Cobertura final da geração de altura: 195 bancos (83 Classic/112 HD), 4.481 quadros. `--check` passou sem diferenças; amostras independentes GDI Classic e segundo decoder BC3 HD passaram (Height/README.md). Demais campos JSON e metas195 preservados (metadata-preservation.json). 26 casos usam fallback42px:25bancosClassic sem PNG correspondente e HD roost.bytes cujo tamanho não permite inferir mipchain; resolver a fonte/formato deste último antes de medir sua altura, sem inventar metadados. Índice regenerado546C#/388Python; Graphify continua uvfalha.


## 2026-12-15 — Auditoria de tempo de carregamento

`Documentation/LoadingTimeReview20261215.md` revisa o código após otimizações anteriores. Candidatos confirmados: fila local/decode/upload sem perfil de transição totalmente coberta, prioridade-1 também em carga local necessária; destruição/recriação e correçõesUV/vegetação da cidade ao voltar de interior; Bank JSON/Sprites porinstância/resume do morador; primeiro LoadAsset síncrono e bancosKoh/preloadembedded sequencial. Propostas: perfil coberto com orçamentocap/geração/finally, caches imutáveis com invalidação e pré-carga exata promovível. Candidatos menores: índiceWebGLlazy, segundo parse geometria porobstáculos e ordem do primeirofilme (cacheRange ainda não provado). Paredes jácacheadas, fade/cargaemparalelo, graça2s,leases/worker/pacotebase/pré-cargapróxima reconhecidos; não apresentados como pendênciasnovas.

Somente relatório e notas; nenhum runtime/configuração/arte/Play/build/save alterado. Sem ganhos em segundos/FPS medidos. GraphifyCLIuvfalha, graph_explorer mapeou índices/bundles/rotas. StatusUnity retornou conectado no fim, porém ferramentasEditor não surgiram no catálogo desta sessão; não foi perfilado player nem controlada partida. Próximo: medirIO/decompressão/decode/criação/upload/prontidão30/60FPS fria/quente/primeira/repetida; implementar perfilcoberto e cacheBank/catálogos, depois geometria cominvalidação.


## 2026-12-15 — Quatro melhorias de carregamento implementadas

`LoadingWorkBudget`/`TowerGameController.LoadingBudget` registram uma probe viva de cobertura opaca para portas, prólogo, retorno e torre/elevador. OnDisable/SubSystem liberam;30s de cobertura contínua limitam flags obsoletas. Relógio compartilhado de8ms60FPS/12ms30FPS para fases de IO/decode, sem aumentar o trabalho durante movimento. StreamedTextures promove o IO local necessário sob cobertura e restaura prioridade antes dos guards de PNG; permite cópia+decode dentro desse relógio, preservando uma cópia e no máximo um upload por quadro, inclusive local+HTTP simultâneos. Uma chamada nativa individual não é preemptível. Budgets, leases e cancelamentos anteriores permanecem.

`TownStaticPreparationCache` guarda catálogo80plantas e malhas procedurais puras por índice, até8MiB estimados, geradas só depois do teste IsBuiltLot. São inputs de CombineMeshes; outputs da cena permanecem caller-owned, sem renderer/material/atlas preso pelo cache. `RetailTownResidentSpriteView.BankCache` compartilha Bank/clipes managed por TextAsset com weak reference, LRU96/2MiB. Não compartilha Sprites nem relógio/estado do morador; altura opcional inválida continua fallback. Ambos invalidam por fonte/estilo quando aplicável, reimport e reinício/reload; EntityId hash com confirmação ReferenceEquals evita colisão semântica. Não foi introduzido cache inseguro de UVs de malhas mutáveis.

`DestinationPreload` prepara6recursos comuns da entrada da torre atrás do gate já opaco, sem selecionar layout/adiantarRNG; espera até0,75s dentro da graça existente2s compartilhada com chegada, em vez de somar outrajanela. Holds são transitórios e cancelamento/desativação não inicia outra carga/trigger. Interiores mantêm rota exata anterior de LoadSceneAsync/prioridade por sala, agora usando o orçamento coberto.

Validação em `Validation/LoadingTime`: Unity6000.6.7f1/CLI1.3.0 recompile final0erros0avisos; groundTruth Console compilationFailed=false/0erros0avisos, sem apagar históricos (5erros transitórios corrigidos de API/expressão desde cursor75, session1dda44ce7cf44e18b285e954d4827cf3). Editor parado:819checks de dadosUnity/cache/igualdade de vértices e triângulos/vida independente do output/clock;221JSONs moradores aceitos,96entries/721110bytes. Offline37cobertura/preload+8Pump+10Bank+vegetação/on-demand/overflow8MiB PASS. Erros iniciais CS0619 GetInstanceID e parêntese foram corrigidos. Nenhum Play/build/save; nenhuma arte/configuração alterada.

Índice551C# atualizado; Graphify query/update continua falhando uvtrampoline. Relatório `Documentation/LoadingTimeReview20261215.md` atualizado. CLI estava fora do PATH visível do sandbox; localizado e utilizado em `C:/Users/tecbr/AppData/Local/Unity/bin/unity.exe` via execução autorizada fora do sandbox, sem controlar a partida. Próximo: perfil frio/quente WebGL/mobile30/60FPS de tempo total/P95/P99/GC/picoRAM e visual/cancelamento em percurso completo; ganhos em segundos não medidos. Validation continua ignorada porGit, sem force-stage nem mudança do .gitignore.

## 2026-12-15 — Moradores esquecidos do disco, filme TOP_WS e atendente do boliche de cabelo preto

`TowerGameController.ForgottenResidents.cs` (moradores, falas, cena da Mie/Kei depois da dança) e `TowerGameController.TowerTopMovie.cs` (filme `Media/Tower/TOP_WS.mp4` ao chegar ao 40F enquanto o Beldo não foi vencido). O que é do original e o que é pedido do dono está em `Documentation/UnusedOriginalContent.md`. Palco da Vivian: `theater_dancer_1..4` = odori1 (dourado), mie, kei, odori2 (vermelho). `RetailTownResidentSpriteView.SetBlackHair` usa `_ResidentCostume.x = 2` em `AzureHdBodyHue.hlsl` (só cabelo ruivo acima de uma altura da célula). Posições medidas na malha capturada; atenção: em `Monsbaiya.obj` cru, mundo x = (1 − x)·64. Compilado, bancos e prévias conferidos no Editor parado; não testado em partida.

## 2026-12-15 — Garotas em casa, Holy Scroll, Maço de Ervas e falas do teatro

- **Garotas em casa** (`TowerGameController.HomeGirlfriends.cs`): chave `home.girlfriends_morning`, ligada em `TryStartWakeUpVisit` quando há rota completa entre Nico, Selfi, Fur e Mia (`CountHomeHelpers`) e desligada na despedida. `TryExitInterior` chama `TryStartHomeFarewell` antes de sair pela porta da rua. Quem acordou o Koh fala primeiro; com rivais, a segunda protesta e todas dizem "eu também". As falas da sala saíram das cenas de acordar (estavam coladas nelas), e a fala "What are you doing!? You're embarrassing me!" da Selfi voltou para a resposta "I'm going.". Não portado: elas seguirem o Koh pela casa.
- **Holy Scroll** (`TowerGameController.HolyScroll.cs`): diferenças corrigidas contra `apply_holy_beam_tile_item.c`, `movement_path_g00371.c` e `ability_eligibility.c`. A troca de lado espera as filas de dano (`ResolveHolySideSwitch` em `CompleteThrownEggTurn`), porque elas usam o índice de `_creatures`.
- **Maço de Ervas**: `BundledHerbsSubtype` = 16 em `BarryShop.cs`; efeito em `ItemEffects.cs`. Pedido do dono, não existe no original.
- **Teatro**: `VivianTheaterPerformance(dancer, scene)` recebe a cena do dia; `_vivianShowAdvances` impede avançar a rota ao rever o show.


## 2026-12-15 — Idle e skipping das crianças

A patrulha já selecionava walk e todos os cels; o achatamento vinha de pivôs alinhados ao chão e alturas uniformizadas, apagando o balanço/hops. Nova Tools/restore_child_native_motion.py autentica TOWN.BIN907725...fe18, lê tabelas Kiku0x800d5e80/88 eMiru0x800d63bc/c4 (pool0x800d739c/a4 e0x800d7410/18), compara clipes e recalibra framePivots/frameScales das6folhasHD Retail/miru,kiku,pool_miru,pool_kiku eArcadeBoy/Girl. Preserva pixels/atlas/clips/ticks/opacidade/paletas/Classic/GUIDs. Copia deslocamento lateral, alturas relativas e air-time da folha nativa, margem0.5pixelHD no apoio. Mantém tamanho de referência por vista; não altera posição lógica/patrulha/colliders nem escreve no runtime.

Fonte de ordem idle/walk: initialize_person_object emtown/person/person_object_lifecycle_g00659.c usa primeiraentrada s16, choose_random_movement_direction usa+4; stand é ação separada usada só como referência de calibração. Ciclos normais4×8 e8×8ticks/60; piscina mantém ticks variáveis. Não trocar as listas.

Editorparado702checks de6bancos/114cels: trajetórias/proporções de corpo porfacing, ciclo completo, moving/rest, pés acima doapoio; erro~1.23e-7world, mínimo~.00416659world. Unit patrulha circular real selecionou walk/7cels/0resets. Tool --check idempotentePASS, demais camposJSON/metas6/6inalterados, preview antes/depois inspecionado. Unity6000.6.7f1 up_to_date0erros;Console0erros0avisos,semnovoserrosdesde107. NenhumPlay/build/save. Índice557C#/390Python;GraphifyCLIuvfalha. Documentation/ChildNativeMotion.md eValidation/ChildrenAnimations. Próximo:observar percursocompleto/troca de direção emWebGL;reexecutarrestore_child_native_motion após regeneração/calibração genérica para preservar o salto.

## 2026-12-15 — Boliche, Fon, loja de monstros

- `ArcadeOriginalSpriteView` compartilha os recortes entre views do mesmo atlas (16 pinos: 11,8 s para 0,08 s no Editor). A partida começa no zoom mínimo (1,8) e devolve o zoom anterior; o strike toca `RetailSfx.Restore`.
- `FonGuardsTheaterDoor` depende só do dia em que ele apareceu (`fon.theaterDoorDay`). `LayoutMonsterShop` dimensiona o painel pela fala.

## 2026-12-15 — Falas originais que faltavam

- `TowerGameController.RetailVisitors.cs`: pessoas e falas do templo 2, biblioteca, moinho, casa da tia (tio = falante 46, banco `ozisan`), Barten, Nico, Nadia e manhãs antes do Beldo. `WottaPool.cs`: pedido do Medalhão da Água, medalhão vendido (flag 4600, entrada de 1000 G) e visita com garota. Cada fala vista fica em `dialogue.visitor.*`.
- A biblioteca só recebeu acréscimos: bibliotecário, memórias de Silverflame e falas dos leitores não mudaram.
- A cena de jantar/casamento é da tia, do tio e do avô; Dai (35) e Kicca (36) falam no templo e na biblioteca.
- Inferido: posições, andares que liberam as conversas da tia (5/10/20/30/39) e quem entrega a Pita grande (Isaac). A entrada comum de 10 G da piscina não foi implementada.
- `BeldoHomecoming`: falas originais da espera e do reencontro (garotas só com a rota completa) e mensagem final depois dos créditos. Ghosh, Jorda e Kewne mantêm falas do remake.
- Espanhol: +234 entradas (`Validation/MissingLines/es.txt`). Alemão e francês caem no inglês quando não há tradução.


## 2026-12-15 — Coelhinha azul do cassino slot81 HD (Codex)

Handoff recente apontava slot81; Beldo braço já constava instalado em ArtExperiments/BeldoArmHD/README.md eCLAUDE12/12, embora notas antigas ainda abertas. Estas notas foram corrigidas sem substituir arte já aprovada. Criados15cels com image_gen integrado, guia exato native TOWN.BIN0x47e18/tabelas0x800d52b4/52bc; identidade cabeloazul/roupavermelha/mei preta/orelhasclaras preservada. Fonte técnica/gerações/prompts/PNG/GIF/Before emArtExperiments/Slot81HD;Documentation/Slot81HD.md reúne reprodução. Tools/install_slot81_hd.py faz alpha<32 e registro escala/translação semmaskclip, preserves12clipes/ticks/loops60Hz,frameIDs eClassic PNG/JSON/metas porSHA256. 15silhuetasIoU≥.80mín.804615,checkoficialidle12/walk20zero falhas. Atlas2592x648 DXT5gzip228997bytes localResources/BaseGameData/Town/Residents/Retail/slot81.bytes +JSONHD,manifesto,HasHdResidentArt/BaseGameBlobKeys. Pivôs poralphaDXT mantêm movimentoverticalnativo com.5pxclearance,metadataalturaoffline. Guidebase slot81 registrado nohd_frame_base. Reinstalação byteidempotente deblob/JSON/manifesto;sidecarInfo regenerável cominstalador.

Unity6000.6.7f1 compile0erros0avisos;Validation/Slot81HD/Validate.cs1535checks/296poses/12clipes4direçõesPASS noEditorparado comdecoderlocalreal/GPUreadback, spritesHD,apoio/semrecorteorelhaspés/espelhamento,Classic↔HDretémrelógio epreferêncianãogravada. PreviewsGPU PNG/GIFinspecionados. Consoleatual0/0,buffercontémerroshistóricosresolvidos. Índice557C#/391Python atualizado. Graphifyquery/update uvfalha. SemPlay/build/saves;percursointeirodocassinoWebGL não observado. NenhumganhoFPSalegado.


## 2026-12-15 — Revisão das pendências de geração de arte

Documentation/ArtGenerationPending.md consolida quatro apresentações incompletas (Killer especial,Garuda warp,Golem punho,HolyScroll11luzes), distinguindo de folhasHDdepersonagens já concluídas. Fontes:HANDOFF inteiro,MonsterAiCorrections,MonsterSpecials,SpeciesActions,HolyScroll/CreateSacredTile,UBoatPuddleView. PulunpaA7/A8dependedefonte/roteiro;UBoatsubmersojáprocedural;plantasclínica1diagnósticonãoreproduzido;pernaextraKohsuperadaporKohSleepFix;vaporjáSteamPlume. Nenhuma nova geração/runtime/Play/build/save/compilação nesta revisão documental. Graphifyuvfalha. Próximo:recuperararte/cronologiaoriginaldosefeitos antesdegerar.

## 2026-12-16 — Saves da segunda torre, itens como no original, Barry, clínica

- **Save "apagado":** `SaveSystem.ReadSlot` recusava andares > 40, então um save da segunda torre (41..140) aparecia vazio. Limite agora 140; `SlotHasData` faz a tela pedir confirmação antes de gravar sobre dados que não consegue ler. Nenhum dado foi alterado.
- **Itens** (`TowerGameController.RetailFeeding.cs`; callbacks D_800DD6B8, gostos em 0x800DDE84, poder de arremesso em D_800DD704; arquivo DUNGEON.BIN = 0xA3000 + VA - 0x80088760): qualquer item pode ser dado ao familiar (menos itens de história, Colar Azul e equipado); recusado cai no chão. Item sem efeito próprio, arremessado, causa dano do tipo dele; se errar, cai no chão. Roche devolve o ovo da forma anterior. Erva medicinal 32–39 PV, Restauração metade+1, Areia branca até 99, equipamento amaldiçoado não melhora com areia. A precisão do projétil não foi decodificada (usa a do Koh sem arma).
- **Regras do dono mantidas:** sinos contam como metal, bola com menos de 10 cargas é lançada pelo familiar, Nyuel recupera todo o MP com ervas, bônus de PV máximo nas duas ervas medicinais.
- **Segunda torre:** saída nos andares terminados em 9, mais o 100.
- **Barry** (`OpenBarryServices`): espada de ferro com menos de 100G e sem espada; Kewne responde se estiver com Koh.
- **Textos de/fr** aceitam `{0}`; `EuropeanMenu.json` guarda os novos (`official: true` = texto PAL).
- **Clínicas:** camas e mesa são colisores baixos. **Kim na academia:** `KimBig/KimLittle.json` próprios com pivô medido. **Despedida das garotas:** segurar Cancelar pula.

## 2026-12-16 — Monstros da segunda torre (pedido do dono, não existe no original)

- `TowerGameController.SecondTowerMonsters.cs`, só com `InSecondTower`. Killer, Maximum e Dragon incluem outros monstros na escolha de alvo (`TryChooseEnemyTarget`); quem dá o golpe final fica com o XP (`GrantMonsterExperience`) e, se subir de nível, recupera todo o HP. A vítima não anda na fase em que é atacada (`_huntedThisPhase`).
- Lutas longe do Koh (mais de 5 casas e fora da sala dele) são resolvidas sem som, log nem pausa (`IsUnseenMonsterFight`).
- `WildSpell`: sem magia nativa, usa a `hiddenSpellId`. Vale o sorteio original de 1 em 4 por monstro (`WildSpellGate`). DeWall, DeMirror, DeRock e LoDown passam por `TryHiddenSupportSpell` (1 em 4 por turno); o espelho do monstro dura 8 turnos e devolve bolas e magias, menos o Mix da espada.


## 2026-12-16 — Efeitos especiais e recuperação de peças VRAM (Codex)

Pedido: concluir pendências visuais e tentar extrair peças de VRAM. Garuda, Killer, Golem e Holy receberam apresentações integradas ao relógio do turno, sem coroutine de controle independente. Novas partials/view helpers em SpecialEffectPresentation, GarudaAbductionPresentation, GolemRocketPunchView, HolyScrollCircleView, MonsterTurnSpriteView.KillerSpecial e KillerNative; pontos de integração em Movement/SpeciesActions/SpeciesAbilities/MonsterSpecials/ItemEffects/controller.OnDisable. Cleanup remove efeitos, restaura offsets e descarta callbacks no cancelamento. Não muda a ordem de ações.

Garuda: cronologia12/16/8/8 ticks de update_garuda_paired_move, som802 na decolagem,1MP, destino pareado de mesma altura e confirmação no fim apenas se ambos sobreviverem. Altura4u/grip.55 e curva são adaptações; prefere outra sala, aceita mesma sala se não houver par externo. Golem: animação0x3F (frames303–318,2ticks), não frame63, foi recuperada pixel a pixel (zero diferenças), instalada no pacote base; sete rastros determinísticos e ida/volta são adaptações. Direção do soco normalizada para um passo por casa; custo8MP mantido. Dano ainda resolve após a animação de retorno, no fim da fase.

Killer: a hipótese inicial de pixels ausentes no banco estava errada. Frames105–129 usam108peças comprimidas carregadas dinamicamente. Offsetsu16 anteriores à cadeia são consumidos somente sem flags0x60; base record->unkC=bank0x16A6800+header[3]0x375C, codec decode_or_copy_resource_pixels.c. 25cels especiais+5lift (30/33/36/39/42), paleta índicesR original,128px/origin63,90 com margem16px (canvas96 antigo cortava lâminas). KillerNative usa30sprites Classic, paletasCPU/GPU,64PPU/âncora corporal comum, sequência4/42/2. HD mantém poses existentes adaptadas; referências agora disponíveis para produçãoHD fiel. Tabelas direcionais0xFFE890/98/A0, pesos2/4/8/2/22/2/2 confirmados. Tool --check compara atlas instalado reproduzível; source hash/pointers/partes/CLUTs/hashes porframe no manifesto.

Holy: centro+11glows com ângulos nativos0xEA7/passo0x155, raio.5 e duração20turnos. Cache separado por estilo com troca viaevento e referência porview; sem alocações noLateUpdate. Extrator recuperou texels+CLUTs inline D_800777E8(SLUS0x4AFE8)/D_800DF3B4(DUNGEON0xF9C54), cobre todas palavras/índices. PréviaGPU dos quads comuns produziu ícone/faixa em vez do desenho circular completo; protótipo foi arquivado em Validation/HolyVram, sem assets de produção. Glows atuais permanecem aproximação estável (neutroClassic/douradoHD); contexto/draw original ainda pendente.

Validação: Editor6000.6.7f1 parado, compilação0erros0avisos. Garuda23+Golem40+Killer1634+KillerNative811+Holy14+HolyStyles9=2531checks; mais2405amostras offline de apoio das5vistas não abaixo doidle. PreviewsGPUClassic/HDKiller, Holy e Golemida/volta inspecionados. ExportadoresKiller/Golem --check PASS; nenhumPlay/build/saves. Console atual0/0; buffer histórico teve errosUBoatPuddleView de outra fixture paralela, sem relação comestes testes, não removidos. Documentação/limites/fontes em SpecialEffectsPresentation.md, SharedVramEffects.md, ArtGenerationPending.md. CODE_INDEX regenerado; Graphifyquery/update indisponíveis poruvtrampoline. Ainda não observado em percurso completo; não há afirmação de fidelidadeHDKiller/drawHoly completa.


## 2026-12-16 — Golpe final da Seraphim igual ao original
- **Fonte:** roteiro do final em DUNGEON.BIN ~0x135E7DC; `advance_actor_attack_sequence` (0x800B348C) e `update_dungeon_actor_behavior` (0x80170F68). Não há animação exclusiva: é o ataque de espada comum, com o contador aumentado em 60, e o Koh fica congelado no ar com a espada erguida (67 quadros a 30/s). Enquanto isso ele clareia 3 por quadro e junta faíscas (1 a 5 por quadro); na descida saem 8 por quadro para a frente durante 9 quadros. A voz começa 48 quadros antes do ataque (a ordem estava invertida).
- **Depois do golpe:** Beldo encolhe 20/4096 por quadro durante 120 quadros, soltando 6 faíscas brancas por quadro (`advance_encounter_actor_effect_phase`, fase 0). As fases seguintes (Beldo pequeno virando e andando) não foram portadas: ele some ao fechar "Oh my god!".
- **Poses:** `Resources/Tower/KohStrikePose.png` (9 quadros x 5 vistas, grupos 124..173 do banco do Koh, `Tools/extract_koh_strike_pose.py`). A folha `koh-retail-attack.png`, usada no ataque comum, só tem os quadros depois do golpe: a espada erguida nunca aparece no combate normal.
- **Adaptações:** no Redesigned, braço erguido da folha HD `lift` e flutuação maior (0,3); espada girada no punho por tabela; luz, tremor, som do golpe e desenho das faíscas. Com "Partículas" desligada não há faíscas.
- `ActorSpriteDepth.Glow` = tinta parcial por quadro. `Validation/SeraphimFinalStrike/Preview.cs` (3996) e regressões do Koh passaram; não testado em partida.

## 2026-12-16 — Interiores: recuperação, aura Classic, madeira e clínica (Codex)
- `TowerGameController.Interiors.cs` protege Load/Leave com geração, finally e lease da cena aditiva; `OnDisable` invalida o trabalho e libera cobertura/controle. Operação nativa já iniciada pode terminar, mas cena não adotada é descarregada. Prontidão de arte mantém limite de 2s. Fixture `Validation/InteriorRecovery/Validate.cs` passou com controller inativo e iterators interrompidos; percurso real/async completo ainda não jogado.
- `StoredFamiliarAura` Classic usa AuraClassic geométrica cromática, sem recorte de OpenBag; HD mantém filamentos. Reconstrução baseada na captura, NÃO extração autenticada do original. Decomp tem família Gouraud `draw_shaded_quad_ring` 0x800A9358, helpers 0x800A8CA8/0x800A8EE8, sem vínculo comprovado à Hut (`koya_into_exe` 0x800C1BA4 só callback opaco). 13 checks e comparação GPU temporal passaram (106740 pixels diferentes).
- `TownInteriorScene.KohFurnitureUv.cs`: somente mesas/cadeiras verificadas das casas2/3 recebem `Reimagined/Town/Home/KohFurnitureWood.png`, madeira nova gerada com imagegen, textura própria512/mips. Primeiro recorte48px rejeitado pelo dono e substituído. Tampo usa UV contínua por superfície. Casa1 não tem conjunto de jantar capturado e fica intacta. CLUTs de vaso/tampa/folhas/flores29005/29057/29131/29132 expressamente excluídos: NÃO usar madeira em cima do vaso. Classic conserva UV original. Fixture32048checks/3casas PASS, previews GPU casas2/3 inspecionados. Não alterar seleção por CLUT parecido sem conferir geometria.
- Clínica1: `TownInteriorScene.ClinicPlants.cs` corrige somente superfície26/page22clut29067, UV(.5,128.5,31,31). HD usa folhas verdes alpha do RedFlowerAtlas; Classic/fallback recorta preto da ilha nativa. Superfície15 era estante e NÃO é alvo. Preview nativo/Classic/HD inspecionado; fixture passou. Vasos/rim/solo/geometria intactos.
- `WebDeferredResourcePacks` conserva AuraClassic, RedFlowerAtlas e KohFurnitureWood locais. Recursos e helpers com metas. Unity6000.6.7f1 compile0erros0avisos/Console groundTruth0/0; semPlay/build/saves. Validation/InteriorFourFixes, InteriorRecovery e ClinicPlants guardam testes/previews; não entram no build. Graphify query/update falhou uv trampoline. Próximo opcional: dono conferir percurso real, cancelamento durante carga nativa e visual em WebGL.

## 2026-12-16 — Pulunpa: paletas azul e rosa (Codex)
Criadas duas LUTs HD adicionais em Resources/Reimagined/Monsters/HD/Pulunpa_Lut_blue.png e Pulunpa_Lut_pink.png (metas Unity), pela ferramenta existente build_monster_hd_variants.py custom. Rampas novas azul-céu/rosa, não fonte original. Reutilizam atlas/máscara existentes; não duplicam sprites nem alteram frames/alpha/pivôs/paletas elementais/spawn. Importação256x4/sRGB/Bilinear/Clamp/uncompressed/no mip. Preview GPU das60cels porpaleta passou e foi inspecionado (olhos/chifres preservados). Validation/PulunpaExtraPalettes/Preview.cs e blue-sheet/pink-sheet; receitas e uso em MonsterHDColorVariants.md. São recursos adicionais prontos para atribuição ao shader, não foram atribuídos automaticamente a elementos/monstros. SemPlay/saves/build. Graphify query falhou uv trampoline.


## 2026-12-16 — Chefes da segunda torre (pedido do dono, não existe no original)
- `TowerGameController.Bosses.cs`: flag `CreatureState.Boss` e tabela `SecondTowerBosses` (um chefe por andar mostrado). Nível = andar + 3, HP x3 (o registro guarda HP em um byte: máximo 255). Imune à mistura Dark Wave, ao Holy Bell, a Go up/Go down, a sapo, confusão e paralisia. Roche, Oleem e Holy Scroll arremessados caem no chão.
- **Elevador:** fica selado (núcleo cinza + selo) até o chefe ser derrotado uma vez (`tower2.boss_defeated.<andar>`); os andares múltiplos de 10 da segunda torre nunca tremem nem forçam a subida (`SecondTowerTenthFloor` em `CanQuake`). O selo depende só da flag, gravada em disco na vitória; se o chefe faltar, tocar no elevador o traz de volta (`RefuseSealedElevator`). Depois o chefe continua aparecendo, sem selo.
- **10º:** Pulunpa com `Pulunpa_Lut_blue` (Redesigned) ou a paleta da água (Classic). **40º:** Beldo sem o braço do Kewne, azul e translúcido (`SetSpectral`, modo 3 de `AzureResidentCostume`), sem evento nem vídeo.
- **Atributos do Beldo** lidos de `../Azure Dreams (beldo).bin` (espécie 56): crescimento DUNGEON.BIN 0xF871C = `05 4B 06 00 00 00 08` (original `03 04 06 00 00 04 08`) e magias 0x0D Poison e 0x2B Grave (SLUS 0x40EB0). Base igual à do jogo. No nível 43: ATQ 34, DEF 21 e HP 120 (ajuste do dono: defesa com o crescimento original 4 em vez de 75, e HP fixo em `Health`). Vale só para o chefe; o Beldo do 40º da primeira torre não mudou. Ele conjura em 1 de cada 4 turnos (escolha do remake).
- Andares múltiplos de 10 da segunda torre não têm Go up (`ForbidsGoUpTrap`). `Validation/BossMonsters/Validate.cs` (681) passou; não testado em partida.

## 2026-12-16 — Magias diretas e habilidades conforme o original
- **Fontes:** efeitos em `dungeon/effect` (`apply_random_*`, `change.c`), `system/util.c` `get_random_scaled_value`, tabela de 51 magias em SLUS 0x41624 e `Documentation/References/AD_Maths.docx` (bateu com o C em tudo que foi conferido). Código em `TowerGameController.SpellRules.cs`. Ids em trios: fogo, água, vento.
- **Antes:** todo status durava 8 turnos (cegueira 20) e nunca errava, cura era 20 ou total, os três elementos faziam o mesmo, DeWall só valia contra golpes físicos e as cargas da bola eram o nível dela.
- **Acerto:** `rand % sorte do alvo < chance`: Poison 32 (água/vento 16), Blind e Bind 16, Sleep 8, LaDown/LeDown nível x 32. Bola arremessada nunca erra, usa nível 30 nos efeitos e `min(4 x nível do Koh, 99)` no dano.
- **Duração:** nível/4 + 0..3 mais 4 (DeWall, LoBlind, LoSleep), 2 (variantes) ou 16 (Poison); Bind 4 (variantes 2 e só contra vento/fogo). LaBlind/LeBlind confundem. Espelho: nível/4 + 4 (DeMirror devolve tudo), + 2 (DeaMirror só vento, DeoMirror só água).
- **DeWall** (água) reduz a 1/4 o ataque e a magia de fogo; DeoWall os de água; DeaWall os de vento. Quem recebe parede/espelho é o primeiro aliado em linha na direção; sem aliado, quem lança (no original a magia se perderia ou iria para o inimigo: adaptação).
- **DeRock:** vida 16 + nível x 2,5, perde 1 por turno; Koh pode quebrá-la com ataque (poder do golpe = ataque + arma, aproximação). Visual por gênero: ver "Obstáculos originais".
- Dano de magia não muda mais com a altura. Misturas Blade: cegueira nível/4 + 16, paralisia nível/4 + 2.
- **Habilidades:** Tyrant fica furioso só 8 a 15 turnos; anorexia do Cyclone usa o nível do alvo; soco do Golem usa arma 8; removido o veneno da Viper no golpe (era invenção do port, o original só reduz o ataque). Conferidas e iguais: Zu, Mandara, Noise, Blume, Dreamin, Baloon, Killer, Volcano, Stealth, U-Boat, Glacier.
- **Univern:** a precisão física 0x7C (124) é a original, cerca de 98% de acerto; o "100%" era o LoBlind dele.

## 2026-12-16 — Toques sob menus, XP no HUD, evento do 2º andar e cadeira do restaurante
- Menus ganham dos botões de toque embaixo deles (`MobileControlsOverlay.MenuCover.cs`): cada janela desenhada por `DrawDialogueFrame` com um menu aberto vira área onde os controles não recebem toque.
- Barra amarela de XP no HUD da torre, abaixo do MP (no Koh, no lugar do MP). `follow.png`/`wait.png` tinham ido para Old Files e os botões de IA ficavam só com o texto: agora usam as moedas `ai-*` nos dois estilos.
- Discussão de Ghosh e Selfi pode ser pulada (segurar Cancelar 2 s ou tocar no aviso); uma moeda de ouro de 200 G fica no chão (valor escolhido pelo agente) (`VisitorArgument.cs`).
- Varinha do Arquimago usa a imagem da varinha comum no chão, na bolsa e nas lojas: não existe arte própria.
- Koh sentado no restaurante desce 0,42 na tela (`DiningSeatDrop`), com a profundidade mantida na cadeira.

## 2026-12-16 — Paleta customizada Golem Boss
Gerada `Resources/Reimagined/Monsters/HD/Golem_Lut_boss.png` a partir de `monsters/44/7` da cópia arquivada de `customPalettes.json`. É uma paleta customizada da Extra 7, não uma CLUT oficial. O gerador `Tools/build_golem_boss_palette.py` usa apenas Python stdlib, mapeia os índices de bronze `[1,2,3,4,5,6,12]` pela luminância da rampa enemy e escreve LUT 256x4 RGB. Meta copia import settings da LUT existente e tem GUID determinístico. Nenhuma folha/máscara/paleta elemental ou encontro foi alterado; a variante fica disponível por `SetHdVariant("boss")`. Verificação PNG/dimensões, luminância e geração repetível passaram. Editor Unity não estava acessível: importação AssetDatabase e preview GPU ainda não verificados. Receita e limitação em `Documentation/MonsterHDColorVariants.md`.

## 2026-12-16 — Golem chefe no 20º andar da segunda torre
`TowerGameController.Bosses.cs` registra Golem no andar 20, associa `HdPalette="boss"` (Extra 7) e usa o mecanismo já existente de chefe: +3 níveis, HP triplo limitado ao byte, imunidades, bloqueio do elevador até a primeira derrota e flag persistente `tower2.boss_defeated.20`. A cada entrada posterior ele reaparece, sem voltar a selar o elevador, conforme o padrão dos outros chefes da segunda torre. O turno do Golem é ancorado ao spawn: jogador/turnos 1–6 resultam em **age, descansa, age, age, descansa, age**. Ele não recebe a ação rápida extra por velocidade, para não quebrar o ritmo. A folga é uma decisão zero (sem movimento, golpe, magia ou IA secundária). Não há fonte original para chefe de Golem/esse ciclo: vieram do pedido do dono.

## 2026-12-16 — Garuda chefe no 30º andar da segunda torre
`TowerGameController.Bosses.cs` registra Garuda no andar 30 com o conjunto de chefe existente (+3 níveis, HP triplo limitado ao byte, imunidades e elevador selado até a primeira derrota, salvo na flag `tower2.boss_defeated.30`). Redesigned usa `Garuda_Lut_extra9`, gerada imediatamente antes desta tarefa. `ActorAI.cs` evita selecionar Koh como alvo enquanto houver familiar vivo e visível (dois familiares ativos ou aliado temporário de ovo); alvo visível significa mesma sala ou até 2 tiles e linha livre, seguindo o alcance de percepção do remake. `TowerGameController.GarudaBoss.cs` efetua uma fuga para a célula caminhável mais distante da equipe depois de cada limiar estrito de HP <66% e HP <33%, com efeitos de teleporte e uma única ativação por limiar. Se um único dano cruzar ambos, as duas fugas são executadas na resolução daquele dano. A semântica dos limiares, preferência de alvo e célula mais distante são regras novas pedidas pelo dono, sem fonte original. `CODE_INDEX.md` regenerado; `git diff --check` passou. Não testado/compilado: `unity` não está no PATH e o plugin informa nenhum Editor alcançável. Próximo: compilar e validar em cena isolada os andares 30/derrota persistente, alvo dos dois slots/aliado temporário e fugas de cada limiar sem Play no save do dono.

Graphify voltou a falhar por `uv trampoline failed to canonicalize script path`; atualização do CODE_INDEX concluída. Unity CLI/Pipeline sem Editor acessível nesta sessão, então compilação e validação isolada do ciclo, selo persistente, aparência nos estilos Classic/Redesigned e desbloqueio ainda precisam ser verificadas. Sem Play Mode, build ou gravação de saves.
## 2026-12-16 — Pulunpa rosa dormindo na casa Rhodes

- `TowerGameController.RhodesSleepingPulunpa.cs` cria um Pulunpa estático sobre o centro do colchão capturado da casa Rhodes (x17.5/z15.5, superfície y0.5), com a pose de sono do banco do monstro. Usa o grupo Fire, que representa a variante rosa no Classic, e `Pulunpa_Lut_pink` no Redesigned.
- O ator recebe uma cápsula sólida e reserva sua célula de navegação. Não recebe `NPCController`, não entra em `_townPeople`, não tem fala e não vira ao interagir. O objeto é destruído com o interior e não grava estado no save.
- `TowerGameController.AmbientTown.cs` chama o spawn ao entrar na casa; `Documentation/CODE_INDEX.md` foi regenerado. `git diff --check` passou. Não compilado nem pré-visualizado: Unity CLI não está instalada no PATH e o Unity Pipeline não encontrou um Editor alcançável. Coordenadas da cama foram inferidas do plano elevado em `Interior_21_rhodes_house/geometry.json`; conferir em uma prévia/Editor antes de Play.
## 2026-12-16 — Limite de dano contra chefes

- `TowerGameController.Bosses.cs` define um teto de `floor(MaxHp * 34 / 100)` por instância de dano para qualquer ator reconhecido pela flag `CreatureState.Boss`; mantém dano mínimo de 1 quando o acerto é positivo e o teto arredondaria para zero.
- `TowerGameController.Movement.cs` aplica o teto antes de acumular e registrar golpes enfileirados. `TowerGameController.ItemEffects.cs` aplica o mesmo limite ao retorno de `SpellOrImpactDamage`, cobrindo magia/impacto e as armadilhas que usam essa rotina. Assim, HP, número e log mostram o dano efetivamente limitado. Instâncias distintas continuam acumulando separadamente no turno.
- CODE_INDEX regenerado. Graphify não respondeu: `uv trampoline failed to canonicalize script path`. `git diff --check` e compilação/validação Unity ainda pendentes; nenhuma partida foi controlada ou save gravado. O percentual é regra solicitada pelo proprietário, sem fonte no original.

## 2026-12-16 — Paleta Extra 9 do Garuda

- `Tools/build_garuda_extra9_palette.py` gera `Resources/Reimagined/Monsters/HD/Garuda_Lut_extra9.png` a partir de `monsters/41/9` no `customPalettes.json` arquivado. A paleta Extra 9 é customizada; não foi tratada como CLUT oficial.
- A LUT RGB 256x4 reutiliza os três canais da máscara criada pelo installer Garuda: corpo `[2..7]`, asas/bico `[12..14]` e ponta da cauda `[8..11]`. Linha 4 é identidade. `.meta` herda as configurações da LUT enemy Garuda e recebe GUID determinístico. Atlas, máscara, paletas elementais e encounters não mudam.
- `Validation/GarudaExtra9Palette/source.json` guarda a origem e hashes. O PNG foi conferido como RGB 256x4; repetir o gerador mantém o SHA-256. CODE_INDEX atualizado. Graphify falhou com `uv trampoline failed to canonicalize script path`; Unity CLI e Editor/Pipeline indisponíveis, sem compilação/importação AssetDatabase ou preview GPU. A LUT não é selecionada automaticamente por encontro.
# 2026-12-16 — Auditoria estática do empurrão da bola de gelo do Glacier

Comparado `TowerGameController.SpeciesActions.TryEnemySpeciesAction` e `SpeciesAbilities.ResolveIceBoulders` com `azure-dreams-decomp-master/src/dungeon/actor/select_creature_action_and_target.c` (MONSTER_GLACIER), `monster/glacier/create_facing_offset_object.c`, `find_nearby_eligible_entry.c` e `update_moving_item_effect.c`.

- Seleção: chance latched 1/4, awareness, alinhamento, alcance 2–8 e checagem de terreno não descendente com subida máxima de 0x20 aparecem equivalentes em linhas gerais.
- Divergência confirmada: se a célula de spawn já está ocupada, `ResolveIceBoulders` finaliza a apresentação sem empurrar nem atingir o ator; no original, `create_facing_offset_object.c` associa o ocupante elegível da célula inicial à bola e o callback o move junto.
- Divergência confirmada: em células posteriores, o remake só aceita como vítima um ator do lado do jogador (`(CreatureIndexOf(hit) < 0) == wild`); o original procura qualquer ator elegível e exclui apenas IDs 0x33–0x36, sem filtro de facção.
- Não foi alterado runtime: o callback nativo avança a bola e o ator em atualizações por tile, enquanto o remake calcula o deslocamento final de uma vez. Uma correção fiel deve modelar o avanço por tile, os obstáculos/alturas e o impacto ao bloquear; não trocar por teleporte simples do alvo.

Auditoria apenas estática; sem Unity/Play/build/saves ou testes. Graphify falhou com `uv trampoline failed to canonicalize script path`. A divergência e o próximo passo estão em `HANDOFF.md`.

## 2026-12-16 — Glacier: empurrão da bola de gelo alinhado ao original

- `TryEnemySpeciesAction` não rejeita mais Koh em tile sagrado para a ação do Glacier. `ResolveIceBoulders` agora associa também um ator elegível que já ocupa o tile de spawn; removeu o filtro de facção e mantém as paredes 0x33–0x36 como bloqueios, conforme `glacier/find_nearby_eligible_entry.c`.
- `PushWithIceBoulder` percorre as casas em ordem, respeitando passagens e altura não descendente; posiciona o ator no último tile alcançável, aplica o dano elemental e a apresentação do ator avança tile a tile. A cadência visual usa 0,08 s/tile (a duração já usada pela apresentação da bola no remake); esse valor de timing é adaptação, não constante extraída da ROM. Fontes: `glacier/create_facing_offset_object.c` e `glacier/update_moving_item_effect.c`.
- CODE_INDEX regenerado e `git diff --check` passou. Graphify falhou com `uv trampoline failed to canonicalize script path`; Unity CLI não está disponível e o MCP não listou uma instância acessível após atualizar o status. Sem testes, Play Mode, build ou saves nesta tarefa. Próximo: compilar e verificar fixture isolada com spawn ocupado, alvos das duas facções, bloqueio/degrau e animação sincronizada.

## 2026-12-16 — Tyrant, Naplass, resistência a status e MP dos chefes
- **Tyrant furioso** ataca quem estiver mais perto, amigo ou inimigo, nas duas torres (`HuntsMonsters`). Um Tyrant familiar furioso, sem inimigo ao alcance, ataca o Koh ou o outro familiar ao lado por 8 MP (`TryBerserkFriendlyStrike`).
- **Naplass** recupera 1 HP por turno dormindo e sempre acorda ao ser atingido, a tempo de responder no mesmo turno (AD_Maths 2.14).
- **Resistência (regra do dono, não original):** `TowerGameController.StatusResistance.cs`. Quando um status ruim acaba, por tempo, item ou cura, a unidade tem 30% de chance de ignorar esse mesmo status por 10 turnos, além do sorteio normal. Não vale para maldição, raiva nem para o cochilo do próprio Naplass.
- **Chefes** têm 50% a mais de MP (`ApplyBossStats`; Beldo 150).
- Testes: SpellParity 12649, BossMonsters 689, MonsterAiParity 17134, MonsterMechanics 1 e 2, SecondTowerMonsters 463 e FamiliarCommandPriority passaram. PartyWalking e SequentialTurns falham só no limite antigo de 80 ms da caminhada (95 ms desde os -15% pedidos). Prévias: `Validation/RestaurantSeat/preview.png` e `Validation/PartyVitalsHud/xp-preview.png`.

## 2026-12-16 — Magias nos três gêneros
- `Validation/SpellParity/Genus.cs` (516): as 15 famílias elementais lançadas por conjuradores de fogo, água e vento, com o id guardado em qualquer gênero, seguem sempre o gênero de quem lança: dano com vantagem, desvantagem e neutro, status, paredes, espelhos, cura e Down. Também cobre magia nativa, bola ensinada, elemento da mistura e monstros selvagens.
- Nomes corrigidos pelo disco (SLUS 0x41624): `NeaBreath/NeaSled/NeaBrid/NeaRise`, `LeBlind/LeBind/LeSleep`, `LoGrave`. A ficha, a Infusão Mágica e o aprendizado por bola mostravam sempre o nome do gênero base (ex.: DeWall num familiar de fogo, que conhece DeaWall); agora usam `CommandSpellName`.

## 2026-12-16 — Paleta fantasma translúcida para Guy (Codex)

`RetailTownResidentSpriteView.SetSpectralPalette(bool, float)` torna reutilizável nos moradores (incluindo o banco `gy` do Guy) a rampa espectral azul já presente no modo 3 de `AzureResidentCostume`, com opacidade padrão de 62%. A seleção é reaplicada ao trocar de frame e a cor original do `SpriteRenderer` é restaurada ao desligar. Não altera atlas nem ativa Guy fantasma em uma cena globalmente, pois nenhum evento foi especificado. A aparência é uma adaptação do remake, não uma paleta original autenticada. `Documentation/CODE_INDEX.md` regenerado e `git diff --check` passou. Graphify falhou no uv trampoline; Unity CLI/Editor não estavam acessíveis, então compilação e preview Classic/Redesigned ficam pendentes. Nenhum Play, build ou save foi usado.

## 2026-12-16 — Obstáculos originais (fogo, iceberg, tornado e rocha do Volcano)
- `Tools/extract_spell_obstacles.py` (`--check` confere contra o disco) grava `Resources/Tower/Retail/Obstacles/*.png` + `obstacles.json` a partir da VRAM compartilhada da dungeon.
- Fábricas em `src/dungeon/actor/position`: DeaRock `create_actor_at_tile` (tabela 0x800E2178, 8 quadros 16x32, 2 ticks, escala 1,5; é uma **chama**, "Wall of Fire", apesar do texto "hot rock"); DeRock `create_actor_sprite_at_tile` (registro 0x800E221C, 24x48, 1,25); DeoRock `create_actor_graphics_at_tile` (0x800DEF08, 16 quadros 32x64, CLUT 0x7E02, escala 1,5 x 2, aditivo); Volcano `create_actor_with_tile_flags` (0x800DEEC0, 32x32, CLUT 0x7E40, rocha de lava).
- O módulo de cada magia fica em DUNGEON.BIN `0x1834800 + (id - 1) * 0x6000`.
- `SpellRockView.cs` mostra os originais: fogo e tornado nos dois estilos; iceberg e rocha só no Clássico (o Redesigned mantém os modelos `TowerObstacleArtView`, e a rocha HD do Volcano ganhou brilho de lava, `_Heat`). Tornado usa `NativeAdditiveSprite.shader`.
- A bola de gelo que o Glacier rola continua sem sprite original. `Validation/SpellParity/Obstacles.cs` e `obstacles.png`.

## 2026-12-16 — Paleta azul Oleem para Mandara (Codex)

Pedido: criar uma variante azul do Mandara com tema Oleem. O banco atual tem três regiões de paleta (corpo vermelho 10–14, ornamentos dourados 2–8, acessórios azuis 18–24). `Tools/build_mandara_oleem_palette.py` gera `Mandara_Lut_oleem_blue.png` 256x4 RGB, interpola cada rampa azul sobre a luminância enemy e mantém a quarta linha identidade; a meta herda a importação da LUT enemy com GUID determinístico. A variante é opcional e pode ser escolhida por `SetHdVariant("oleem_blue")`; encontros não foram alterados. Oleem é tema/adaptação visual, não CLUT original do Mandara. `Validation/MandaraOleemPalette/source.json` registra as cores/hash. Estrutura PNG conferida e `git diff --check` passou; Unity compile/preview GPU não executados (Editor indisponível), sem Play/build/saves.

## 2026-12-16 — Chefes Manoeva (60º) e Mandara (80º) da segunda torre (pedido do dono, não existem no original)
- `TowerGameController.BossAbilities.cs`; cadastro em `SecondTowerBosses` (`Bosses.cs`). Valem as regras gerais dos chefes (elevador selado até a primeira derrota, imunidades, HP x3 limitado a 255, MP x1,5, dano máximo de 34% por golpe).
- **Manoeva:** todo golpe ou magia a que ela sobrevive cria duas cópias (casas livres vizinhas, limite de 32 unidades). As cópias têm a aparência e o nível dela e metade do HP que ela ainda tem; são Manoevas comuns. Ela não perde HP ao copiar. Golpe com a Vital Sword ("Live Sword" no pedido) não cria cópias. Paleta `Manoeva_Lut_boss` (carmesim, cores do remake, `Tools/build_manoeva_boss_palette.py`).
- **Mandara:** SpineWall, com alguém alinhado a até 6 casas e caminho livre: 1 em 3 turnos, 12 MP (custo do Grave). Percorre 6 casas em linha reta até a primeira parede. Casa livre ganha uma vinha de 60 de HP (obstáculo inerte como a pedra do Volcano; não nasce sobre itens nem no elevador). Quem está na linha, de qualquer lado, leva o dano do LaGrave (poder 24, fogo, nível do chefe) e fica 3 turnos sem andar, mas pode fazer o resto; ser tirado da casa solta. Koh tentando andar não gasta turno.
- `IsHeldByVine` zera o passo em `AddIntent`. Familiares só atacam vinhas se não houver outro inimigo. Visual `SpineVineView.cs` (malha do remake, nos dois estilos). Paleta `oleem_blue`.
- Frequência, MP, HP das cópias e cores são escolhas do remake. `Validation/BossAbilities/Validate.cs` (1161) passou; não testado em partida.

## 2026-12-16 — Arte HD do tornado e da rocha de lava; tile de lava nos dois estilos (Codex)

- `Resources/Reimagined/Tower/Retail/Obstacles/Tornado.png` é uma reconstrução pintada por código local, guiada pelo recorte alfa dos 16 cels originais. Os cels passam de 32×64 para 128×256 (folha 2048×256); `obstacles.json` na mesma pasta atualiza x/y/width/height e compensa `scaleX/scaleY` por 4. Os 16 tempos de 2 ticks, pivô relativo, transparência e shader additive são preservados. O recurso Classic original não foi sobrescrito.
- `Resources/Reimagined/Tower/Obstacles/Rock.png` agora mostra basalto escuro com fissuras incandescentes na malha do Volcano; o shader existente `_Heat` permanece responsável pelo brilho/pulso. O PNG anterior e sua `.meta` estão em `ArtExperiments/VolcanoTowerArt/Before/` para restauração. A rocha Classic original em `Tower/Retail/Obstacles/VolcanoRock.png` permanece intacta.
- Tile independente: `Tower/Retail/Obstacles/VolcanoLavaTile.png`, 32×32 Classic e 256×256 no overlay Redesigned, com importação Point/Repeat para Classic e Bilinear/mipmaps/Repeat para HD. Não foi ligado a um andar, pois não há mapeamento de piso vulcânico nos temas de torre existentes.
- Gerador reprodutível: `Tools/build_volcano_tower_art.py` chama `Tools/build_volcano_tower_art.ps1` (PowerShell/.NET System.Drawing, sem bibliotecas Python externas). Preview e hashes: `ArtExperiments/VolcanoTowerArt/`. A sessão Higgsfield exigia reautenticação e não havia chave local para o imagegen; por isso a arte é uma interpretação procedural, não gerada por modelo e não uma extração original.
- Integridade estática: cels/alpha/catalog, dimensões (2048×256, 512×512, 32×32 e 256×256), bordas do tile, GUIDs/metadados e backup conferidos; `Tools/build_code_index.py` atualizou o índice e `git diff --check` passou. O Graphify falhou no `uv trampoline`; não houve compilação/preview GPU no Editor, Play, build ou alteração de saves. Pendente: compilar e inspecionar tornado e material `_Heat` no Editor parado; tile segue como recurso separado.

## 2026-12-16 — Snowman e Ifrit HD
Tools/build_snowman_ifrit_palettes.py gera LUTs opcionais white_blue e white_red (braços coloridos e corpo branco) e brown (castanho e âmbar). Sem mudança de encontros. Unity indisponível para prévia.

## 2026-12-16 — Lava fluida
Tools/build_volcano_tower_art.ps1 gera VolcanoLavaTile em 32 e 256 px com ruído periódico deformado. Bordas iguais nos dois eixos, prévias Lava-*-grid.png em ArtExperiments/VolcanoTowerArt. Texturas estáticas sem atribuição a andares. Sem Unity.

## 2026-12-16 — Snowmen 90F
Bosses/SnowBoss, Movement, SequentialTurns, EnemyTheft, SpeciesActions e ItemEffects. Dupla nível 91, vitória conjunta persistente, salto em vez da ação a cada 4/5 turnos dentro da sala, destinos após movimentos. Escolha de balanceamento de 25% por tentativa para bola alinhada a 2–8 e 25% para bloco fixo a distância 2 se não lançou bola. Roslyn sem erros nos sete arquivos. Compilação global externa sem pacotes UI/Input, sem Play. Graphify falhou no uv.

## 2026-12-16 — Guy, chefe do 100º andar da segunda torre (pedido do dono, não existe no original)
- `TowerGameController.GuyBoss.cs`; cadastro em `SecondTowerBosses`. Espécie nativa `GUY` (0x30), nível 99, ATQ 210, DEF 215, sprites de morador `gy` com `SetSpectralPalette` (azul translúcido). Golpes físicos usam o clipe `attack` montado com os cels de ação já presentes no banco HD; magias mantêm `action_04`.
- **HP 700 / MP 500:** não cabem no byte do registro. O HP vive em `CreatureState.Health` (`MonsterMaxHealth(actor)` dá o máximo real; o limite de 34% por golpe vira 238). O MP é 250 com todos os custos pela metade (`ConservedMpCost`).
- **Três gêneros:** `UnitElement` devolve os três bits; pela fórmula original, qualquer elemento tem vantagem sobre ele. Ao lançar magia usa o elemento da própria magia (`CastElement`). Nos dados extraídos, o Hikewne aparece sem gênero; não foi alterado.
- Seraphim (subtipos 11 e 12) causa o dobro. Mudança de nível não tem efeito nele.
- **Turnos** (contam quando ele percebe o Koh): no 5º teleporta 4 casas para trás (menos, se não houver espaço); no seguinte, se o Koh estiver em linha livre, golpe de 30 fixos ou fruta de 40 HP (50% cada; sem ferimento, sempre o golpe); fora de linha, fruta. Lavagem cerebral em familiar à vista até 6 casas: 1 em 4 turnos, acerto do Blume. Magias DeoWall, DeaMirror, Breath, LoGrave e LoBlind: 1 em 2 turnos (`SpellOdds`).
- **Despedida:** `BeldoScene.Farewell`, no fim do turno da derrota: vira para o Koh, ajoelha (`gy_kneel`, só de perfil), fala, e some em 1,8 s. Música MemoriesOfHerosFather durante a cena. Se o Koh cair no mesmo turno não há cena.
- `Validation/GuyBoss/Validate.cs` (759) passou; a cena não foi vista em partida.

## 2026-12-16 — Ifrit 70F
IfritBoss, Bosses, BossAbilities, Movement e ClearGenerated. Rain Fire usa 8 MP pelas regras de espécie, exige Koh na mesma sala ou corredor conectado, até oito marcas. Impacto no fechamento do turno seguinte com poder da Pillar Ball (id 4, Rise), depois lava persistente 35 por turno até trocar de andar. Chefe marrom 73. Validation/Ifrit70/check.ps1 executou 100 sementes com substitutos para gráficos e cálculo do dano. Roslyn sem erros nas parciais da mecânica. Compilação externa incompleta por pacotes Input/UI. Graphify falhou no uv, Unity só expôs status.

## 2026-12-16 — 100º andar da segunda torre: arena do Guy (pedido do dono)
- `RetailTowerFloor.CreateGuyArena()`: planta da arena do Beldo (layout 1: sala 17x17, passarela de 3 casas, chegada 5x5) sem o vão central, montada com os tiles do 1º andar (geometry_2b / tiles_t2): xadrez 61/62 com borda 49/50, rosetas 41–48, emblema 16–40 no centro, passarela com tapete 65–70, braseiros 111 nos cantos externos (casas fechadas). Não é um layout do disco.
- Andar interno 140 = `TowerFloorRules.GuyFloor`: só o Guy, no centro (`BossEncounter.Cell`); sem monstros, reforços, itens, armadilhas ou ovos. Câmera girada 180° e minimapa inteiro, como no 40º.
- Elevador em (32, 26): selado até a primeira derrota do Guy; depois "Subir" toca a subida normal e `CompleteElevatorAscent` termina em `ReturnToTown(true)`. Os andares com final 9 continuam com "Sair da torre".
- `Validation/GuyArena/Validate.cs` (300) e `preview.png`; não testado em partida.

## 2026-12-16 — Nyuel preto, chefe do 50º andar da segunda torre (pedido do dono, não existe no original)
- `TowerGameController.NyuelBoss.cs`; nível 53, HP 255, MP 120, regras gerais dos chefes (elevador selado até a primeira derrota).
- **Cura:** magia própria dele (DeHeal, cerca de 31 HP) com menos de 60% do HP, em 1 de cada 3 turnos.
- **Dois tiles:** só ao andar; o segundo passo é planejado a partir do primeiro (pode virar) e para ao lado do alvo. Usa `_thiefFollowUps`/`ApplyFastMovement`, como a fuga dos ladrões. Continua com uma ação por turno, mesmo com Speed (`TakesQuickMonsterTurn`); Slow ou uma vinha tiram o passo duplo.
- **Paleta preta:** `Nyuel_Lut_black.png` (HD, `Tools/build_nyuel_black_palette.py`) e `MonsterPalettes.NyuelBlack` (Clássico). Novo: `BossEncounter.ClassicPalette` + `MonsterTurnSpriteView.SetClassicPalette` dão cores próprias por índice a qualquer chefe no Clássico. As duas listas de cores devem ficar iguais.
- `Validation/NyuelBoss/Validate.cs` (1300) e `preview.png`; não testado em partida.

## 2026-12-16 — Cor do clarão de golpe crítico (pedido do dono)
- `CombatOutcomes.cs`: clarão branco quando Koh, familiar ou aliado de ovo acerta o crítico; vermelho só quando um inimigo acerta (`_criticalFlashRed`). Mesma duração e força nos dois. Vale nos dois estilos.

## 2026-12-16 — Ícones do minimapa mais escuros (pedido do dono)
- `MiniMap.cs`: todas as marcas saem 30% mais escuras (`MapMarkerShade`) e o Koh usa um verde fundo, para não sumir no piso verde. Opacidade mínima da pulsação 30% → 45%; armadilha ativa 50% → 65%.
## 2026-12-16 — Reconciliação de checkpoints do HANDOFF (Codex)

Auditei os checkpoints antigos de fluidez/CrispText, seletor de idiomas, preview HD do Beldo, recuperação de interiores e plantas da clínica contra as entradas posteriores de validação. Também encerrei o rascunho de geração do braço do Beldo, que foi substituído pelo banco instalado e pelo preview validado. As tarefas foram marcadas completas nos checkpoints porque os registros posteriores documentam compilação, fixtures e/ou preview aprovados. Não executei esses testes novamente nesta auditoria: o Unity CLI não está disponível no PATH e a sessão não expôs chamadas de execução do Editor. Os itens principais continuam `needs test` quando ainda pedem percurso em jogo, WebGL ou aparelho; esses testes manuais não foram declarados concluídos. Naquela auditoria a SpineWall aguardava a ferramenta de imagem; as artes foram geradas e integradas em 16/12 (ver nota abaixo).

## 2026-12-16 — Desempenho dos chefes da segunda torre
- **Streaming:** nenhum chefe tem arquivo próprio em StreamingAssets. Todos usam o atlas e a máscara da espécie; as paletas são LUTs de 0,2 a 3 KB em Resources (20 KB no total). Manter assim: cor nova = LUT, nunca atlas novo. Guy usa `gy`/`gy_kneel`, que já estão no pacote base.
- **Subida de andar:** `PrepareElevatorDestinationArt` já pede a arte do chefe do próximo andar; não pede mais monstros ao subir para o 100º nem ao sair dele.
- **Vinhas:** `SpineVineView` compartilha 4 formas + laço e um material (antes malha e material por vinha), pré-criados ao montar o andar da Mandara, e desliga o `Update` ao terminar de crescer.
- **Laços:** `IsBoss` sai na hora em andar sem chefe; `TickVineHolds` sai sem laços ativos.
- **Guy:** a pose ajoelhada é alugada (`LoadForOwner`) e liberada com o andar.
- Limites que já contêm o resto: 32 unidades por andar (cópias da Manoeva e vinhas contam) e MP do Ifrit (cada chuva deixa no máximo 8 casas de lava). Medição: `Validation/BossAbilities/Perf.cs`.

## 2026-12-16 — Leituras do save em memória e Cristal de Vento arremessado
- `TownSaveVariables`: em Play, os inteiros/booleanos da cidade ficam em memória (`ReadInt`). Uma leitura de PlayerPrefs custa ~20 µs no Windows (registro) e a cidade fazia cerca de 11 por quadro (moinhos, hora do dia, estágio da Nico). Toda gravação de chave `ad_town_` tem de passar por essa classe; em Edit Mode lê sempre o PlayerPrefs. `Capture` agora também guarda a palavra de flags com só o bit 31 ligado (antes era perdida).
- Medido e mantido: as varreduras de `WallFade`/`LightPools` custam no máximo 0,06 ms com 250 objetos (`Validation/BossAbilities/ScanCost.cs`).
- **Cristal de Vento arremessado num monstro não o teleporta** (original): o callback do cristal 3 é `apply_return_magic_item` (0x800C0230); arremessado (tipo 0xD) vai para o golpe comum de item (poder 4). Quem remove o alvo é a fruta Oleem (`use_return_magic`, 0x800C2624). O port já faz assim.
- `EnsureTitleBackground` não inicia corrotina com o controlador desligando (erro ao sair do Play durante a abertura).

## 2026-12-16 — Arte da SpineWall e Rain Fire via Adobe

- Adobe Firefly gerou e removeu o fundo de 14 texturas: Classic e Redesigned para a parede de espinhos, laço de prender, rachadura/trilha de chão, broto, quebra, marca do Rain Fire e tile de lava. Source URNs e caminhos em `Documentation/SpineWallRainFireArt.md`.
- `SpineVineView` usa os sprites estilo-aware e mantém a malha provisória como fallback. A trilha aparece durante a progressão existente de 0,06 s/casa; o broto cede à parede em 0,3 s; a vinha quebrada permanece 0,28 s antes de sair. Seed espelha e varia ligeiramente a altura. `TowerGameController.Movement.RetireTowerHitView` chama a quebra quando a vinha perde HP.
- `TowerGameController.IfritBoss` usa os novos avisos de piso e lava em ambos os estilos, com fallback aos visuais prévios. Oito casas, 8 MP, cooldown, dano, turno de impacto e dano periódico de lava não mudaram.
- Importação alfa validada: Classic Point/sem mip/256 px; Redesigned Bilinear/com mip/512 px. Unity 6000.6.7f1 recompilou sem erros e Console atual reportou 0 erros/0 avisos. `CODE_INDEX.md` regenerado. Graphify `query` e atualização falham no uv trampoline. Sem Play/build/save; falta conferir occlusão, tamanho e legibilidade num preview de cena parado.


## 2026-12-16 — Clipe de ataque físico do Guy com a folha HD existente (Codex)
- Feedback do dono rejeitou a prancha genérica criada anteriormente. Ela foi removida e não foi integrada.
- `gy.json` Classic e `Reimagined/gy.json` agora expõem `attack` em oito direções, formado somente por cels 35–49 que já existiam na folha HD aprovada. Três quadros por direção, total de 32 ticks; não altera atlas, escala, pivôs nem clipes originais. `QueueMonsterSpriteAction` passa `casting` para `PresentGuyAction`: golpes físicos usam `attack`; magias continuam em `action_04`.
- Prévia dos cels selecionados: `ArtExperiments/GuySilhouetteHD/attack-clip-preview.png`. IDs em `ArtExperiments/GuySilhouetteHD/frames35-49-labeled.png`. A vista de costas é uma carga/avanço da própria folha existente, não uma pose de soco nova. Isto reaproveita arte aprovada; não afirma ter desenhado cels novos.
- JSON validado: 8 direções, índices dentro de 60 quadros e duração de 32 ticks em Classic/HD. Unity 6000.6.7f1 terminou compilação pelo Editor com 0 erros/0 avisos atuais; `git diff --check` passou. Sem Play, build ou saves. Graphify `query` ainda falha no uv trampoline. Próximo: conferir no Editor parado o golpe físico nas 8 direções e assegurar que magias continuam usando `action_04`.

## 2026-12-16 — Montagem da cidade mais leve (CPU e RAM)
- A cidade é remontada a cada saída de interior e volta da torre. `RemoveHalWell`, `CutBuiltLots` (nova, separada de `ApplyTownConstruction`) e `RepairCherrlWindowFacade` usam a matriz do objeto em vez de uma chamada nativa por vértice, só copiam a lista de triângulos quando algo sai, e destroem a cópia do mapa que substituem (`ReleaseTownMeshCopy`). Antes ficavam 5 cópias inteiras (102 mil vértices cada) além da visível; agora nenhuma.
- `TownUvPatches` (novo): cerca e poço guardam só os vértices que mudam e editam a malha visível. Corrige também a troca de estilo na cidade, que atualizava uma cópia fora da tela.
- Ao criar outro reparo no mapa: editar a malha visível se `IsTownMeshCopy`, ou trocar e chamar `ReleaseTownMeshCopy`.
- `Validation/TownBuildCost/Measure.cs`: hash de todos os triângulos e UVs, idêntico ao de antes.
- **Avaliado e não feito:** comprimir `tiles_vNN` (16,8 MB cada na GPU, um por vez): DXT5 altera visivelmente 16% dos pixels; BC7 fica bom, mas aumenta o download em ~9 MB. PNGs de StreamingAssets já estão no mínimo sem perda.

## 2026-12-16 — Coleta de lixo e handlers do celular
- **Texturas HD:** `RentDecodeBuffer` reutiliza um buffer (até 12 MB; o maior atlas tem 11,2) em vez de alocar um por textura. No navegador o coletor não roda no meio do quadro, então cada array novo fazia a memória da aba crescer. A decodificação fatiada (celular) lê o buffer por vários quadros: com `_softJob` ativo nunca entregar o compartilhado. `raw` pode ser MAIOR que `rawBytes`.
- **Alocações por quadro:** nome do Koh (`GetString` em memória durante o Play), fecho da checagem da piscina, chave dos ícones de toque, largura do ouro, `FindEggSpecies`/`UnitProfile` sem lambda. O que sobra no HUD é 1 alocação do IMGUI por texto desenhado.
- Regra: não pôr lambda que captura variável dentro de método chamado por quadro (o fecho é alocado na entrada do método, mesmo sem usar); separar em outro método, como `BeginMiaPoolDate`.
- **Celular:** `CollectGarbageBehindFade` coleta com a tela coberta nas trocas de área/andar; `ReleaseIdleMemory` (aviso de memória baixa e `EnterBackground`) solta pré-cargas e atlas fora de uso; girar o aparelho solta os controles presos.
- **Página web:** aviso com botão de recarregar quando o navegador encerra os gráficos (`webglcontextlost`, 5 idiomas), sem seleção de texto/menu de toque longo/rolagem elástica, pinça do iOS antigo não amplia a página, tela cheia só é pedida onde existe.
- `Validation/MobileGc`: `Measure.cs` (métodos por quadro), `Gui.cs` (HUD, grava `gui.txt`), `Decode.cs` (pixels idênticos), `context.js` (Node).

## 2026-12-16 — Lote de construção ao lado do bar (pedido do dono)
- O lote 4 (casa 24, 28, noroeste no original) foi para a grama livre à direita do bar, origem (105, 74). O número do lote não mudou: um prédio já construído nele aparece no lugar novo. Cabem os cinco prédios (colunas 1–13 do lote; o muro começa em x 119).
- Nomes no carpinteiro conforme a tela (x para a direita, z para baixo): noroeste (5), nordeste (7), sudoeste (28), sudeste abaixo do bar (31), sudeste à direita do bar (4). Traduções em es/de/fr.
- `Validation/LotMove/Top.cs`: vista de cima e em perspectiva com os prédios nos lotes de `place.txt`.


## 2026-12-17 — Reposicionar Pulunpa rosa na cama Rhodes

A captura do dono mostrou o Pulunpa na área do tapete. O spawn foi movido da coordenada inferida anteriormente `(17.5,15.5,y0.5)` para `(17.5,11.5,y1.0)`, célula `(17,11)`, no centro entre os apoios capturados da cama (x11..12 e x23..24, z11..12). O ator continua estático, dormindo, sólido e sem interação/fala; paletas Classic e Redesigned não mudaram. Arquivo: `TowerGameController.RhodesSleepingPulunpa.cs`. Unity 6000.6.7f1 recompile passou sem erros. Não foi usado Play Mode. **Inferência:** a coordenada do colchão foi derivada dos apoios/obstáculos da geometria; falta conferir visualmente em Editor parado.

## 2026-12-16 — Memória no celular, sem perda de qualidade
- **Folhas indexadas Classic (45):** importadas em R8 (1 byte por texel) em vez de RGBA32: 6,6 → 1,6 MB cada, em todas as plataformas; ficam carregadas mesmo no Redesigned, como reserva. Só o vermelho tem dado e a cobertura é exatamente "índice diferente de 0". Leitores: `AzureMonsterPalette.hlsl`, `ActorSpriteDepth`, `FusionGlow`, `ActorGroundShadow` (`_RedCoverage`) e `MonsterPalettes.ReadPixels` (devolve alfa reconstruído). **Shader novo que leia o alfa dessas folhas precisa derivá-lo do índice.**
- **Máscaras de variante HD (48):** DXT5 → DXT1 (o shader só lê RGB), cores idênticas: download 10,6 → 4,7 MB e metade da memória no PC. No celular decodificam em R8/RG16 quando verde/azul são vazios (`DxtSoftwareDecoder.UsedChannels`). Depois de refazer uma máscara com o encoder DXT5, rodar `python Tools/transcode_mask_blobs_dxt1.py --apply`.
- **Redesigned não baixa mais as animações Classic** de Pulunpa e Flame (StreamingAssets/Monsters/Community), que nunca apareciam e ficavam na memória; são pedidas ao trocar para o Clássico.
- **Só no celular:** os cinco bancos de poses do Koh usados só na cidade (34 MB em RGBA) não ficam presos; cache de retratos 48 MB em vez de 128.
- `Validation/MobileMemory/Validate.cs` e `Validation/PaletteShader/*`: zero diferença de pixel. Não medido em aparelho.

## 2026-12-16 — Árvore que cresce com a torre (pedido do dono, não existe no original)
- `TowerGameController.TowerTree.cs` + `TowerTreeMesh.cs`. Fica em (32,5; 34), no gramado do antigo lote noroeste. Estágio pelo recorde: 8º andar broto, 18º pequena, 28º adulta, 10º da segunda torre gigante (`TowerTreeStage`). Vale para saves que já passaram desses andares.
- A gigante tem um buraco em arco entre as raízes (1,36 x 2,15), voltado para o caminho. É só visual: não leva a lugar nenhum.
- Kewne comenta cada estágio na primeira aproximação (janela do tutorial, tópicos 21–24), só se estiver ao lado do Koh; `town.tower_tree.seen` guarda o último estágio comentado. Estágio pulado não é comentado depois. Textos nos 5 idiomas.
- Perto da gigante a câmera recua até 2,1x e baixa para 29°, senão só o tronco caberia na tela. Colisão só do tronco.
- Clássico usa a página 12 capturada (casca e folhas das árvores da cidade); Redesigned usa `TreeBark`/`TreeLeaves`. A árvore só muda de estilo ao remontar a cidade, como a vegetação.
- `Validation/TowerTree/Validate.cs` (26) e `preview.png`; não vista em partida.


## 2026-12-17 — Turnos da torre sem lixo e liberação de assets entre salas
- **Turno:** de 526 para 69 alocações e de 0,36 para 0,23 ms com 24 monstros (Editor). `TurnSystem.ResolveTurn` (Core, `../AzureDreams`, fora do git; importar com `python Tools/sync_core.py`, com `TMPDIR` definido e `DOTNET_ROLL_FORWARD=Major` para os testes) usa arrays reaproveitados em vez de ~14 coleções por fase. `EnemyStepTest`/`FamiliarStepTest` substituem as lambdas do planejamento; buscas em `TurnQueries.cs` (`ThrownEggBlocking`, `IceBlockIndexAt`).
- Regra: lambda que captura variável de laço ou parâmetro aloca na entrada do bloco mesmo sem ser usada.
- **Memória:** salas são cenas aditivas e nada chamava `Resources.UnloadUnusedAssets`, então tudo que era visto ficava na memória até fechar o jogo. `TowerGameController.AssetUnload.cs` libera com a tela preta: na volta da torre, a cada 6 trocas de sala (3 no celular) e em aviso de memória baixa. Não roda em título, prólogo, cenas do Beldo, créditos nem na pista.
- **Textura guardada só em `MaterialPropertyBlock` é descarregada** (era a causa das fachadas cinza): guardar também num campo, como `TownHouseDoor._facadeTexture`. `Validation/SessionLeaks/Unload.cs` monta cidade e torre, descarrega e lista o que se perder; rodar ao criar um property block novo com textura. `WarmedShaders` mantém os shaders aquecidos no título.
- Vazamentos com dono agora: figuras baixadas pelo morador da pista (`RacetrackResidentSpriteView`), malhas das estantes do Dr. Hal e da parede do teatro.
- `Validation/TurnCost`: `Measure.cs` (custo do turno) e `Trace.cs` (simulação com semente: 800 turnos idênticos entre o código antigo e o novo). Core: 139 testes, com 60 mil comparações contra o resolvedor antigo. Não testado em partida nem em WebGL.

## 2026-12-17 — Montagem do andar e da cidade com menos CPU e lixo
- **Andar da torre (`RetailFloorMesh.cs`):** cada face do disco é decodificada uma vez por conjunto de tiles (`RetailFacesOf`) e os buffers da malha são reaproveitados. Refazer o andar: 20,8 → 8,6 ms e 12.093 → 13 alocações (Editor). Vale também em jogo: Elevação/Fenda e o nivelamento refazem o andar inteiro.
- **Cidade, a cada saída de prédio:** os reparos da malha capturada (102 mil vértices) leem com `TownMeshScratch` (listas compartilhadas, válidas até a próxima chamada do mesmo método) em vez de `mesh.vertices/uv/GetTriangles`. Soma das etapas: ~48 → ~5 MB de lixo. `CutBuiltLots` edita a cópia existente; `AssignTownMaterials` casa os materiais por nome uma vez só; a malha da árvore da torre é estática e compartilhada (não destruir).
- Conferência: `Validation/TurnCost/FloorHash.cs` (24 andares x 2 estilos, 1,5 milhão de vértices idênticos), `Validation/TownBuildCost/Measure.cs` (hashes iguais) e `Steps.cs` (custo por etapa). `Validation/MobileGc/Views.cs`: componentes por quadro sem alocações.
- O perfil de build `Web` já usa exceções explícitas, sem símbolos e Brotli; os valores pesados em `ProjectSettings` são sobrescritos por ele.

## 2026-12-17 — Fractal da torre a 30 imagens por segundo, em faixas
- Cada imagem do fractal (Redesigned) custa em média 0,65 ms e até 0,94 ms em 1080p numa RTX 3060 aquecida (3 a 8 ms com a placa ociosa, em clock baixo), e era refeita a cada quadro, sem limite (144 vezes por segundo num monitor de 144 Hz). Agora `BakeFractal` desenha a próxima imagem em faixas horizontais divididas entre os quadros de 1/30 s e a troca quando fica pronta: custo menor e uniforme. A primeira imagem do andar (ou após mudar o tamanho) sai inteira.
- Ao mexer: os parâmetros são congelados no início de cada imagem (`SetFractalBake`), senão as faixas não casam.
- `Validation/MobileGc/FractalBands.cs` (51): igual à imagem inteira nos 16 padrões (0,07/255 em média, arredondamento), ritmo a 30/60/144 fps.
- Comparado à imagem girando do Clássico (`Validation/MobileGc/BackdropCost.cs`; imagem 0,12 ms por quadro): a 60 fps o fundo inteiro custa 26 ms de GPU por segundo contra 7 da imagem (antes das faixas, 45). Ao medir GPU no Editor, aquecer a placa antes.
- Medidos e sem o que ganhar: interiores (6 ms, atrás do fade), componentes por quadro, HUD da torre (0,16 ms), cálculo de golpe (0,006 ms).

## 2026-12-17 — Pulunpa dos Rhodes, Guy ajoelhado e ataque do Killer

A posição anterior (17.5,11.5) era uma cadeira. TowerGameController.RhodesSleepingPulunpa usa agora o colchão medido em Interior_21_rhodes_house/geometry.json, superfície 46 X9–11 Z17–18 Y0.5 sob a 47. A posição X10.15 deixa espaço para o travesseiro. Cena e geometria inspecionadas, sem ver o ator em partida.

gy_kneel usa o perfil anterior e as quatro vistas de ArtExperiments/GuySilhouetteHD/kneel-directions.png em Classic e HD, com espelhamento do renderer. O Editor carregou 480×96 e 1620×324. Killer HD recebeu quadros 80–109 e máscara no mesmo atlas. MonsterTurnSpriteView.KillerNative e KillerSpecial compartilham o tempo das poses. Arte adaptada por imagegen das referências KillerSpecial30.png e killer-hd-gpu.png, sem alegar reprodução exata. Manifesto hd_streamed atualizado. Montagem e prévias em Validation/RhodesArt17. A prévia GPU revelou a inversão de origem vertical do atlas, corrigida e reconferida após recarga. Unity compilou sem erros. Console mantém 7 erros e 3 avisos, incluindo exceção do Inspector e aviso de atlas antigo durante a recarga. Sem Play nem build. Holy Scroll ainda depende da identificação do desenho nativo.
- **Celular (`MobileProfile.Active`, pedido do dono):** o fractal é calculado uma vez por andar (`ShowStillFractal`), numa imagem quadrada maior que a tela, e `RetailTowerBackdrop.shader` (`_FractalStill`) a gira e aproxima com os mesmos valores do padrão ao vivo. Param só a transformação das formas, a deriva e o fluxo das cores. Tamanho em degraus, para a barra de endereço do navegador não refazer a imagem. PC não muda. `Validation/MobileGc/FractalStill.cs` (147) e `fractal-still.png`.

## 2026-12-17 — Patty HD pela silhueta
Tools/hd_frame_base.py guides patty --scale 8 gera as bases originais de paty (36 quadros em idle, walk e action_04). ArtExperiments/PattySilhouetteHD contém a cópia anterior, guias, retrato aceito, seis folhas imagegen, pack.py --install e preview.png. Adaptação visual livre das poses, com sete vistas de diálogo, sem forçar a máscara Classic. Substituídos BaseGameData/Town/Residents/Retail/paty.bytes e Reimagined/Town/Residents/Retail/paty.json. Clipes e tempos preservados, 221 px de altura em solo e 0,5 px de folga medidos após DXT5. Pivôs laterais e salto ajustados visualmente. Não reaplicar fix_patty_walk_alignment.py da folha anterior. Editor parado importou 683491 bytes e carregou 12 mips. Sem Play, build ou medição de IoU. Graphify falhou no uv.

## 2026-12-17 — Vivian HD e repouso original
Tools/hd_frame_base.py guides vivian --scale 8 cria guias do banco Classic. ArtExperiments/VivianSilhouetteHD guarda fontes imagegen, cópia anterior, preview e pack.py --install. Banco vivian.bytes e vivian.json HD com 36 desenhos adaptados do Classic e 7 vistas extras remapeadas de 39–45 para 36–42. Retirada a substituição por batidas de pé, reproduzindo os 12 clipes e tempos nativos. Caminhada de oito tempos já constava no JSON. Apoios medidos no DXT5, alturas adaptadas. Não reinstalar os scripts antigos de foot tap. Tools/check_vivian_hd.py passou, Editor parado carregou 626990 bytes e 12 mips. Compilação sem erros. Console com 16 avisos e erro de comando editor_status anterior à instalação. Graphify falhou no uv. Sem Play/build. Conferir a dança em partida.

## 2026-12-17 — Árvore da missão noroeste
TowerTreeMesh.cs remodelado nos dois estilos. Broto com duas folhas curvas, jovem com ramos baixos, adulta com copa de 3 e topo Y4, gigante com tronco de diâmetro 7 no chão, topo Y11 e arco 1,36 × 2,15 em X local zero. Raízes curvas e copa de 11,2. TowerGameController.TowerTree.cs atualiza raios e Camera.cs ajusta foco e distância. Sem alteração de destino, gatilhos ou falas. Validation/TowerTree/Validate.cs atualizado para novo raio, 26 PASS, stages.png prévia HD. Editor parado mediu oito malhas, compilação e Console sem erros. Sem partida ou build. Graphify falhou no uv.

## 2026-12-17 — Revisão de performance em áreas novas (só medição)
- `Documentation/PerformanceReview20261217.md`; scripts em `Validation/SceneDraws`. A malha da cidade é um objeto só: 111 desenhos e 47 mil triângulos por quadro em qualquer ponto (dividida por superfície e área de 64: ~42 e ~15 mil). No PC o ganho é desprezível; medir em celular antes de dividir (ver riscos no documento).
- Medidos e sem o que ganhar: piso da torre, gravação do progresso no Windows, varredura da água, primeiro uso dos sons e componentes por quadro.

## 2026-12-17 — Supersamplagem, bloom e efeitos
- `Documentation/PostEffectsReview20261217.md`. Ordem por quadro: cena supersamplada → grade (2:1 bilinear ou `Area Downsample`) → profundidade reduzida (`Grid Depth`: x = profundidade, y = névoa) → oclusão/névoa na grade → `Finish` amplia com pixels nítidos e soma o bloom liso. Celular, Nativo e quantização retrô usam a passada única.
- HDR de 64 bits em computadores (espaço gamma: 32 bits deixa 33 de 128 azuis claros), ligado em Play por `UrpRenderScale`.
- Shader de água novo precisa ser reconhecido em `IsWaterMaterial` (`TowerGameController.WaterView.cs`), senão fica sem espuma/refração: as cópias só são feitas com água à vista.
- `Validation/PostFx/Validate.cs`; antes em `Validation/PostFx/Before`.
- Cópias de cor/profundidade para shaders transparentes: pedir em `SceneCopyPass` (`AfterRenderingOpaques`), nunca na passada de pós-processamento: lá a cópia sai depois dos transparentes e a água lê uma textura vazia.

## 2026-12-17 — Controle, menu do elevador, Jorda e ajustes de HUD
- **Analógico do controle** (`TowerGameController.GamepadFeel.cs`): as quatro direções remapeáveis liam o analógico um eixo por vez, cada um com zona morta própria. A direção saía torta e um analógico gasto, que não chega a 71% para um lado, não movia o Koh na torre. Com o mapeamento padrão, `ReadMove()` lê o analógico como um vetor: zona morta redonda 0,2, velocidade total a 0,8, puxão leve para as direções retas. Na torre e nos menus, a partir de 0,35 vale como direção cheia (`DigitalStick`). Mapeamento alterado pelo jogador volta ao caminho antigo. Teclado, direcional e o analógico da tela continuam iguais. Todo uso de `_move.ReadValue` agora passa por `ReadMove()`.
- **Inventário pelo controle:** o bloqueio de Alt (Alt+Tab pode deixar Alt marcado) valia para qualquer aperto; agora só para a tecla (`InventoryPressed`). Um aperto durante um passo ou com o mapa cheio aberto fica guardado por 1,5 s e abre o inventário quando o passo termina (antes era perdido). A causa exata do relato não foi reproduzida; estes são os dois caminhos que perdiam o aperto.
- Rótulos de botão (`BindingLabel`, `WithInteractHint`/`WithCancelHint`) mostram os do controle quando ele está em uso, mesmo com os botões de toque criados.
- **Menu do elevador** (`Checkpoints.cs`): cima/baixo escolhe a linha (Sim/Não; Salvar/Subir sem salvar/Voltar; Substituir/Voltar) e confirmar executa. A linha selecionada mostra o botão de confirmar; cada menu abre na resposta de antes (confirmar duas vezes sobe sem salvar). F/ataque continua salvando. O menu da segunda torre também mostra o botão na linha escolhida.
- **Efeitos gráficos pelo controle** (`TowerGameController.FormNavigation.cs`): a página não tinha navegação nenhuma. Cima/baixo andam pelas linhas e rolam a lista, esquerda/direita mudam sliders (5% por toque) e opções, confirmar liga/desliga. `FormNavItem()` antes de `HudFormRow` marca a linha como selecionável.
- **Jorda tirando a maldição:** `Inventory.DungeonItems` devolve cópias, e a purificação alterava as cópias: o item que ele citava continuava amaldiçoado. Agora usa o índice no inventário real (`Inventory.RemoveCurseAt`).
- Som de negativa (`LiftFail`, 0x510) ao tentar equipar com item amaldiçoado preso (`ShowLockedEquipmentMessage`, vale para Koh e familiares).
- Barry dá a espada de ferro com menos de 200 G (era 100); Kewne usa o retrato 4 nessa fala.
- Itens no chão desenham antes dos atores (`GroundItemSortingOrder` = −1; brilho dos raros −2): monstro sobre item fica na frente.
- Minimapa: marcas 1,5 casa (mínimo 5 px). HUD: XP prata, MP azul-escuro quando cheio.
- **Golpe diagonal que não acertava (1º andar):** quando um familiar mistura magia com o golpe do Koh (o Kewne faz isso), o golpe vira a mistura, e ela testava o alvo da frente pela linha de visão (`FamiliarHasSight`), que recusa a diagonal com buraco ou degrau baixo na lateral. O golpe sumia, mas o monstro acertava o Koh normalmente. `TryCastSelectedMixMagic` agora usa `CanStrike` para o alvo da frente. `Validation/DiagonalCorner/Sight1F.cs`: 5.932 diagonais (andares 1 e 2) em que o golpe alcançava e a mistura não. Não visto em partida.
- **Bônus de altura igual ao original (pedido do dono):** saiu o ±25% do remake (`ScaleElevationDamage`). `WithItemCombatEffects` grava a altura das duas casas em `ActorRecord.GroundHeight` (formato do PS1, negativo para cima) e restaura no fim, e `Combat.HeightModifier` dá ±1/8 no poder de ataque, antes da defesa, a partir de 32 unidades de desnível. Vale para todo golpe físico, inclusive misturas de espada. Teste `Validation/ButtonsOffGamepad/Height.cs` (poder 80, defesa 20): 35 de cima, 30 no nível, 25 de baixo. Magia não muda com a altura (original).
- Varinha elemental: nas partes de magia da mistura (onda, invocação, área, Blade de água) o poder vira 2x + nível se o elemento bate (Arquimago: sempre), via `WandSpellPower`; no golpe físico das misturas Sword/Blade não há bônus de varinha.
- Validação: compilação sem erros; `Validation/ButtonsOffGamepad/After.cs` (192 posições do analógico e Alt + controle). Menus e oclusão não vistos em partida. Backups em `Validation/ButtonsOffGamepad/Before`.
## 2026-12-17 — Árvore gigante e plantação nordeste (Codex)
TowerTreeMesh, TowerGameController.TowerTree e TownNaturalSurface.shader usam texturas da cidade com repetição maior em unidades de mundo, sombra nos sulcos e sob a copa e variação entre grupos de folhas só na gigante Redesigned. Escolhas visuais do remake. Editor parado, Validation/TowerTree/giant.png conferido, shader sem erro e Validate.cs 26 PASS.
TowerGameController.Construction limpa após CutBuiltLots a terra e plantas restantes em X88..98 Z28..36 da malha Monsbaiya.obj, usando grama da vizinhança no lote 7 ocupado. Editor isolado confirmou só material 30145 na área livre para academia, teatro, boliche, cassino e arcade. Lote vazio e construção distante mantiveram os 152 triângulos de terra e 76 de plantas. Console atual sem erros nem avisos. Sem Play, build ou saves. Graphify falhou no uv.
## 2026-12-17 — Koh HD em repouso e corrida (Codex)
Resources/Reimagined/Tower/KohLocomotion.png. ArtExperiments/KohHDBase/IdleRun-v2 contém before.png, guias Classic e HD, seis fontes imagegen, pack.py, poses.png e cycle.gif. Cinco vistas com espelhamento para oito. Cotovelos flexionados, apoio e registro pela cabeça, oito fases por passada dupla. Silhueta como referência, não cópia exata (IoU local .61–.83, variação nas diagonais e nas mãos). Caminhada idêntica nos 64 quadros, Classic, JSON e taxas preservados. 72 células verificadas e importação Unity 3264x1536 com 136 sprites/pivôs PASS, Console atual limpo. Sem Play ou teste de equipamento em movimento. Graphify falhou no uv.

## 2026-12-17 — Registro da cabeça HD do Koh (Codex)
IdleRun-v2/register.py após pack.py usa cabeça de repouso por direção nos 48 quadros de corrida lateral/diagonal. Instalado registered-atlas.png em Reimagined/Tower/KohLocomotion.png. Largura superior constante nas seis vistas, sem ilhas alfa>128, linhas 110+ intactas, repouso, caminhada e frente/costas intactos. Prévia registered.gif. Editor em Play, sem interferência, Console atual limpo. Graphify falhou no uv.

## 2026-12-17 - Venda de itens, Maço de Ervas, Mia seguindo, louça da Patty, taxa de itens da torre
- **Venda:** Barry, Wreath e a loja de monstros compram qualquer item, menos equipamento em uso (familiares não ficam na bolsa de itens). Preço: equipamento usa a tabela do Barry; o resto usa `item_resale`; item sem valor sai por 1 G (`CurrentItemResalePrice`, BarryShop.cs). Ovos na loja de monstros mantêm o preço do Master; outros itens usam o mesmo preço (`MonsterShopOffer`).
- **Maço de Ervas (16):** cura 150 (`BundledHerbsRecovery`), sem bônus de PV máximo; no Barry só aparece com a 1ª quest do Roost feita (`town.roost.stage` >= 1). Descrições en/pt/es atualizadas.
- **Ervas da loja na torre:** no disco a Erva Medicinal gerada no chão é a erva 15 (a 1 tem flag 0x10, nunca gerada); no remake a 15 é a da loja. `SecondTowerItems.RemapRetailItem` troca 15 por 1 na segunda torre e na reciclagem do Barong. A 16 não está em tabela nenhuma.
- **Taxa de itens da primeira torre igual ao original** (`spawn.c`): `TowerItemTrapManager.SelectItem` usa `SecondTowerItems.RollLoot(..., secondTower: false)` (pesos 128/85/32/1, sem os itens 0x40; random16 % total). Saíram o sorteio 1/4 provisório, o suplemento de 5% espada/escudo/pergaminho e os raros 1/5000 (o Picket dourado continua com os dele). Contador da Pita (`TowerGameController.RetailFloorLoot.cs`: +0x33..0x36 por andar, acima de 0x100 1 em 4 vira Pita, 1/16 Pita grande; zera por ida, não fica no checkpoint). Ouro por orçamento (`PlaceFloorGold`: 75 / 200 do 12º / 700 do 22º, ± metade). Cristal de Vento do chão só com menos de 2 na bolsa e só na 1ª torre. Oleem (12,9) entrou na tabela como fruta 9. Ovos continuam no sorteio do remake (os pesos de ovo do disco são carregados em tempo de execução, não estão no SLUS).
- **Ervas da loja (15 e 16) não aumentam o PV máximo**; só a erva 1 (a da torre) aumenta.
- **Mia seguindo Koh** (`TowerGameController.MiaStalker.cs`, pedido do dono): nos estágios 13/14, fora dos prédios, ela fica na borda da tela (até 16% da largura), a 3,5–11 casas; olhada de frente, corre para a borda; fora da tela, reaparece na borda; a até 2,4 casas para e dá para falar. A célula fixa (96,40) não tem fonte no disco (nenhuma posição OSETDT decodificada); ela só servia de ponto de nascimento.
- **Louça da Patty:** `MoveRestaurantBillKoh` usava a altura da cadeira (Koh sentado desce 0,24) e afundava os pés; agora põe o Koh no chão (`RestaurantFloorPosition`), também na fuga.
- Compilado sem erros; nada testado em partida.

### 2026-12-17 — Diagonais do Koh HD
ArtExperiments/KohHDBase/IdleRun-v2/register-diagonals.ps1 após register.py. Reimagined/Tower/KohLocomotion.png recomposto com limpeza alfa nas diagonais superiores, franja unificada e corrida inferior com topo 35/34/35/36 repetido. Base y>=132 e direções cardeais intactas. Checagens offline, prévia up.png e importação Unity 3264x1536 OK. Sem partida.

### 2026-12-17 — Luvas do Koh na torre HD
KohSpriteView.cs e KohSpriteView.EquipmentHD.cs usam pontos de contato medidos no atlas de 192 px e nos equipamentos 4x para repouso e caminhada. Mãos ocultas estimadas pelo antebraço. Renderização segue o braço próximo. Ataques, corrida, cidade, Classic e PNGs preservados. Unity compilou, Console atual 0/0, Validation/KohGrip/Validate.cs 216 posicionamentos em objetos inativos, test.png prévia composta. Sem partida. Graphify falhou no uv.
- **Log sempre no topo (pedido do dono):** fora de diálogo, `DrawMessageWindow` usa o log compacto do celular em qualquer plataforma (`DrawCompactMobileLog`: topo esquerdo, 3 linhas, as mais novas, fundo 10%). O log do PC embaixo, com barra de rolagem do histórico, saiu (`_messageLineScroll` removido). Diálogos continuam na janela de baixo.
- **Monstro acordado pelo grupo** (pedido do dono): se um golpe do Koh, de um familiar ou de um aliado acorda o monstro, ele não age no resto daquele turno (`_wokenByPartyThisTurn`, limpo em `BeginSequentialTowerTurn`; também vale para o Naplass, que antes revidava no mesmo turno). Acordado por outro monstro, age normalmente.
- **Som do save:** escolher "Salvar" no menu do elevador toca só o som de confirmar; o som de sucesso (0x702) toca só quando o jogo é gravado (`WriteCheckpoint`).
- **Segurar passar turno sem inimigos perto** (`HasNearbyPartyMonster`, raio de combate): pula a animação do turno, até 20 turnos por segundo (`_fastWaitReady`). Com monstro perto, o ritmo normal continua.
- **Itens do remake na tabela da torre:** com o fim do suplemento de equipamento e dos raros 1/5000, a Espada enferrujada, o Escudo de ouro, o Escudo do caçador de demônios, o Escudo sombrio e a Varinha do Arquimago (na 1ª torre) tinham parado de aparecer. Agora estão em `SecondTowerItems.Loot` nas duas torres: Espada enferrujada 85, Escudo de ouro 32, Escudo do caçador de demônios 32, Escudo sombrio 1 (como a Espada sombria), Arquimago 2 (antes só na 2ª torre). Pesos escolhidos pelo agente. Maço de Ervas e presentes (Creme, Rosas, Bolsa, Anel, Pato) continuam fora: são de loja/evento.

## 2026-12-18 - Textos, controle na galeria/alojamento, dicas de botão, log de 6 linhas, caçadores
- Texto corrompido corrigido: caçador do bar (`Interiors.cs`, "CaÃƒÂ§ador" → "Caçador") e dois comentários. Varredura dos arquivos de texto de Assets: nenhum outro caso.
- Traduzidos: abas da galeria e a pergunta de compra de ovo na loja de monstros.
- **Galeria pelo controle/teclado** (`HandleGalleryInput`): cima/baixo trocam a aba, esquerda/direita a imagem, confirmar baixa. **Alojamento, vaga com ovo ou vazia:** os botões (chocar, retirar, guardar, colocar) usam a navegação de `FormNavigation` (`_hutFormShown`); ficha do familiar e fusão já tinham.
- **Dicas de botão com controle:** caça-níquel e roleta citavam o "botão ×" do PS1, agora citam o botão de confirmar atual (`CasinoConfirmKey`); dica da engrenagem e o botão "Familiares [F]" do inventário usam o mapeamento (`BindingLabel`, que já troca para o controle quando ele está em uso).
- **Log:** 6 linhas no PC, 3 no celular (`CompactLogLines`).
- **Segunda torre:** monstros que caçam outros monstros ignoram os da mesma espécie (`CanBeHunted`). Na primeira torre (Tyrant furioso) não muda.
- **Chefes (ajustes do dono):** Ifrit e Mandara +250 de MP, cada Snowman +60 de HP (`ExtraMp`/`ExtraHealth` em `BossEncounter`). MP acima de 255 não cabe no registro: o chefe guarda metade e paga metade de cada custo (`BossHalfMp` em `ConservedMpCost`, como já era o Guy). HP acima de 255 fica em `_bossMaxHealth` (`MonsterMaxHealth`, usado também no teto de 34% por golpe).
- **Guy:** o golpe em linha reta virou um avanço até a casa na frente do Koh (`GuyDash`, 0,18 s) e então os 30 de dano; só acontece se ninguém estiver no caminho.
- **Chefes sempre nascem:** se não sobrar casa livre em sala, `TryFindAnyBossCell` usa qualquer casa livre. Monstros que caçam monstros nunca atacam chefes (`CanBeHunted`).
- **Atributos dos chefes sem limite de 255** (pedido do dono): `ApplyBossStats` calcula sem teto. ATQ/DEF acima de 255 vão para `ActorRecord.OverflowAttack/OverflowDefense` (novos no Core, fora do registro do PS1, zero para todos os outros; `Combat` soma no poder de ataque e na defesa efetiva; Core reimportado com `Tools/sync_core.py`). HP em `_bossMaxHealth`. MP: o chefe guarda MP ÷ divisor e paga custo ÷ divisor (`BossMpDivisor`, divisor = ⌈MP/255⌉; o Guy cai no mesmo caminho com 2). HP base agora usa o HP da tabela do nível ×3, não mais o byte já limitado. Sorte e agilidade continuam de um byte.
- **Menu de temperar (Barry):** mesmo layout das páginas de comprar/vender (texto 128–210, linhas a partir de 212, rodapé em 350), com o ícone de maldição e "Voltar" com a dica de cancelar.

## 2026-12-18 — Patty HD, ritmo e alinhamento
paty.json e ArtExperiments/PattySilhouetteHD/pack.py preservam pivôs alinhados pela cabeça e tempos HD. Walk 64 ticks, idle 140. Serve adapta action_04 em ida e volta de 60 ticks para o restaurante (TownStoryServices e Restaurant, reset ao interromper). Escolha do remake. Classic e pixels intactos. Editor parado PresentFrame com sprites marcadores, 1776 amostras, 43 índices em 4 direções, retorno idle OK. Compilação e Console atual limpos. Sem Play ou build. Graphify falhou no uv.

## 2026-12-18 — Cherrl HD
Refiz cheril, cheril_bed (coelho), cheril_window (xale), cheril_recovery e pool_cheril com ImageGen. Fontes, backup, pack.ps1, encode.py --install, prévias e Check.cs em ArtExperiments/CherrlMotionHD. BaseGameData bytes + Reimagined JSON. Todas as listas nativas de quadros conferidas contra Classic, restauração de idle e action_05 nos três bancos reduzidos. Pausa HD 116/6/7/6 ticks, caminhada integral. Descida adaptada em 20 ticks no PlayCherrlFaint, sem mexer na pose da clínica. Alinhamento pela cabeça e base medida depois de BC3, folga mínima 0,489 pixel com alpha > 0. Arte e cadência adaptadas, algumas poses reutilizadas ou espelhadas. Editor parado com atlas reais 138 índices e 1426 entradas PASS, compile e Console atual 0 erros e 0 avisos. Sem Play/build. Graphify falhou no uv.

## 2026-12-18 — Selfi HD e ciclos
Redesenho equipado de 55 células em BaseGameData/Town/Residents/Retail/selfy_equipped.bytes com referência da folha anterior. Reimagined selfy_equipped, selfy e pool_selfy com pivôs medidos em BC3, 1,5 pixel de folga e cadência adaptada. Cidade Classic e HD recuperam sequências da cópia ArtExperiments/SelfiProportions/Before-selfy.json. calm_heroine_idle protege a nova folha. Fontes e montagem em ArtExperiments/SelfiMotionHD (pack.ps1, encode.py --install, Before). Editor isolado 110 células HD / 634 entradas, Console atual limpo. Sem Play ou build. Graphify falhou no uv.

## 2026-12-18 — Nico HD, SpineWall 3D e Rain Fire
Nico HD em Resources/BaseGameData/Town/Residents e Reimagined (niko, pool_niko, YoungNico), panturrilhas, traje de piscina e piscar frontal, clipes e pivôs. ArtExperiments/NicoMotionHD/pack.ps1 e encode.py --install, Before e prévias. calm_heroine_idle preserva os clipes novos. Editor parado apresentou 91 cels em 864 entradas.
SpineVineView usa malhas em ambos os estilos, oito hastes e duas espirais, laço 3D, trilha e quebra. IfritBoss, Movement e SpellPresentation usam queda compartilhada com Acid Rain, meteoro acelerado por marca na fase final, lava após impacto. Ajustes visuais do remake. Unity recompilou, Console atual limpo e teste isolado das cinco malhas, quebra, zero gotas antecipadas e oito no turno seguinte passou. Graphify indisponível por falha uv. Sem Play, build ou saves. Conferir em jogo a oclusão, as transições de pose e o ritmo.

## 2026-12-18 — Piscadas HD de Nico e Cherrl
Em Resources/Reimagined e BaseGameData/Town/Residents/Retail, os bancos niko, pool_niko, cheril, pool_cheril, cheril_bed e cheril_window reutilizam corpo, apoio e escala do repouso durante a piscada. A região dos olhos vem do quadro fechado correspondente. De costas o sprite permanece estável. Os cels 42/44/46 de Nico também são compartilhados por poses de diálogo. Sequências, tempos, caminhada, retratos e Classic preservados. Após regenerar as folhas, reaplicar Validation/ResidentBlink/pack.ps1 e verify.py --install (com numpy e Pillow, Before da mesma versão). Comparação DXT5 de caminhada, limites da diferença na piscada e metadados PASS. Console atual sem erros. Sem teste em partida.

## 2026-12-18 — Selfi HD
Resources/BaseGameData e Reimagined/Town/Residents/Retail. selfy 0–32 usa cabeça de orelhas arredondadas por vista e passos alternados, com repouso fixo. selfy_equipped 0–15 mantém a pose ao piscar. pool_selfy idle/action_05 fixa a pose neutra. Adaptação visual das folhas existentes. Validation/SelfiCycle/pack.ps1 e install.py, backup Before. Verificados BC3, cabeça idêntica por direção na cidade, 7 poses de diálogo e 39 células da torre preservadas no mip principal. Console atual sem erros, sem Play ou build.

## 2026-12-18 — Preparação da Mia HD
ArtExperiments/MiaHD-Prep contém cinco grades de silhuetas, referências, retratos Miya 0–6, metadados e instruções. Cobertura dos 42 quadros da cidade e 15 da piscina verificada. Guias reproduzidos com hashes iguais. Sem geração, instalação, alteração em Assets ou Play.

## 2026-12-18 — Wall elemental
TowerGameController.Wall.cs, SpellPresentation.cs, FloorMesh.cs e Shaders/ElementalWall.shader. Família 5 sem mistura usa duas camadas com 16 faces, raios 32/24 e giro oposto 1 para 2, inspirados em dungeon/effect/motion/draw_cylindrical.c, draw_concentric_effect_layers.c, draw_double_cylinder_effect.c e effect/sprite/draw_shaded_textured_cylinder.c. Vínculo exato com Wall não confirmado. Desenho, escala e fases adaptados. Alvo próprio usa o tempo de viagem para erguer a barreira. Em distância a chegada visual é antecipada 0,16 s. Mesmo fim de turno e fallback anterior sem shader. Unity compilou e Console 0/0. Validation/Wall/Check.cs PASS, três prévias GPU, encerramento antecipado e normal em cena isolada. Sem Play ou WebGL. Graphify falhou no uv. A preparação anterior da Mia está em ArtExperiments/MiaHD-Prep/README.md.

## 2026-12-18 — Animações de 13 famílias de magia
TowerGameController.SpellShapes.cs, SpellPresentation.cs e FloorMesh.cs. Malha dinâmica reutilizada por efeito simultâneo, shader DustMote, fases de carga, percurso e impacto no tempo existente. Brid, Breath, Rise, Poison, Bind, Blind, Down, Grave, Sleep, Heal, Forth, Mirror e Rock em ambos os modos. Mistura, Wall, chuva e fumaça continuam em suas rotas específicas. Referências do dungeon/effect original incluem spawn_ring_sparks.c (32 direções), update_expanding_spiral_motion.c e update_triple_flash_effect.c. Desenhos e associação a cada família são adaptações, sem confirmação quadro a quadro. Validation/Spells/Check.cs passou no Editor parado com 39 variantes, cinco amostras, cancelamento, reutilização e percurso refletido (sem disparar a corrotina de brilho da reflexão). Validation/Wall/Check.cs passou. Console 0 erros e 0 avisos. Sem Play, saves ou WebGL. Índice atualizado, Graphify indisponível por erro uv.

## 2026-12-18 — Armas no ataque de Koh
KohSpriteView.cs usa a pose realmente exibida para prender o cabo à luva e girar espada/varinha pelo cabo na torre. Pontos medidos na folha attack 192px, mão escondida estimada e arco adaptado. Validation/KohSwing/Validate.cs passou 3024 comparações de posição entre estilos e conferiu a empunhadura em 21 armas × 3 escudos × 8 direções × 3 fases. Render.cs e Classic.cs com prévias inspecionadas. Unity compilou, Console sem erros. Sem Play ou WebGL. Graphify falhou no uv.

## 2026-12-18 — Fur HD com vestido do retrato
ImageGen com Fur_variant0_frame0, fur-poses e preview de FurHD/FullSheet-v1. ArtExperiments/FurPortraitDress contém vistas, caminhada, gestos, repouso, pack.ps1, encode.py, preview.png e Before. Não foi usada a arte rejeitada de FurDressHD. Instalados BaseGameData/Town/Residents/Retail/far.bytes e Reimagined/Town/Residents/Retail/far.json. Atlas 2592×1944, 41 cels de 324. Leve variação vertical no repouso, passo intermediário espelhado nas vistas frontal/traseira. Comprimento da saia e costas inferidos. A atendente do boliche continua compartilhando o corpo da Fur, com cabelo preto. Classic e pool_far intactos. Validate.cs passou 544 amostras das 17 sequências no Editor, Console 0/0. Sem Play ou build. Graphify indisponível por falha uv.

## 2026-12-18 — Mia HD, cidade e piscina
ArtExperiments/MiaHD-Prep contém cinco lotes ImageGen guiados pelos retratos 0/6, Classic e HD, pack.ps1, encode.py --install, Before, preview.html a 60 ticks/s e Validate.cs. Substituídos mia.bytes e pool_mia.bytes em BaseGameData/Town/Residents/Retail e os dois JSONs Reimagined correspondentes. 42+15 quadros, pés medidos após BC3, altura de repouso 200 px adaptada, mip0 idêntico nos pares 0/18, 1/24 e 2/30. Mantidos clipes, tempos, poses compartilhadas com óculos na cidade e Classic. Editor isolado 864 amostras PASS, Console 0/0. Sem Play nem build WebGL. Graphify falhou no uv.

## 2026-12-18 — Repouso HD da Fur e Vivian
Bancos far e vivian em BaseGameData/Town/Residents/Retail (.bytes) e Reimagined/Town/Residents/Retail (.json). Nas folhas Classic o topo varia 0/1/2/1 e 0/1/0/-1 px com sola fixa. Adaptação HD em blocos BC3 de 4 px, reaproveitando o corpo em repouso e ancorando as botas. Mudam também as poses compartilhadas com action_05 e início/fim de alguns gestos. Clipes, ticks, caminhada, piscina e Classic preservados. ArtExperiments/FurVivianIdle/Before, IdleBlocks.cs, preview.png e Validate.cs (10096 amostras, Console 0/0). Reaplicar depois de regenerar as folhas antigas. Sem Play/build. Graphify falhou no uv.

## 2026-12-18 — Cyclone HD V2
Espécie 29. Frente e verso ImageGen pelo guia Classic, projeção angular e espinhos em Spin.cs, compactação em encode.py. ArtExperiments/CycloneHD/V2 contém fontes e Before. Instalados Cyclone.json HD e StreamingAssets/HdArt/Monsters/HD/Cyclone e Cyclone_VariantMask.dxt5z. Preservados 80 índices, ações, ticks e LUTs. Inclinação e repouso adaptados. Validate.cs atualizado para escala atual e outras espécies com HD, 896 amostras, 48 giros, 56 seleções. A prévia do Editor reteve a primeira largura em cache, DiskRender.cs validou os arquivos finais diretamente com seis renders. Graphify falhou no uv. Sem Play ou build.

## 2026-12-18 — Flame HD, fogo do elmo
FlameFireHD.shader amplia a coluna no topo (1,68× largura e até 1,75× altura com margem dinâmica no ataque), acende o interior da viseira e projeta línguas laterais com oclusão pela armadura. Ajuste artístico. Botas, Classic e atlas preservados. Validation/FlameHelmet/Render.cs e All.cs no Editor, GPU com os 60 quadros e sono de frente/perfil. Pixels de efeito acordado 1291→2269 e 853→1810, adormecido 238/193 e 137/111 inalterados. Sem Play ou build WebGL.

## 2026-12-18 — Moradora genérica HD
Interpretada como narder (center_nada, biblioteca, academia e teatro). Arte ImageGen a partir do atlas, 21 quadros em Resources/BaseGameData/Town/Residents/Retail/narder.bytes e alturas em Reimagined/Town/Residents/Retail/narder.json. Mesma escala 4,5 e clipes. Rosto fixado por direção, respiração e passos alinhados. ArtExperiments/TownswomanHD contém fonte, backup, pack.ps1, encode.py e Validate.cs. GPU/Editor isolado 384 amostras PASS, BC3 com apoio y293 nos 21, Console 0/0. Sem Play ou build. Classic, ran e pool_narder preservados.

## 2026-12-18 — Clown HD, sono
Substituídas somente as cinco poses de sono 55–59, com cauda enrolada, mãos sobre o ventre e foice no ombro. Arte ImageGen a partir da referência HD, não extraída do disco. ArtExperiments/ClownHD/SleepV2 contém backups, pack.ps1, encode.py e validação. Clown.json e dois blobs Clown e Clown_VariantMask em HdArt/Monsters/HD. 896 amostras, 56 combinações, 6 renders de GPU, Console 0/0 no Editor parado. Sem Play ou WebGL.

## 2026-12-18 — Vovô HD
gigi (grandpa e library_keeper) em Resources/BaseGameData/Town/Residents/Retail/gigi.bytes e Reimagined/Town/Residents/Retail/gigi.json. ImageGen pelas referências Classic e HD, 21 poses com uma bengala, olhos visíveis, cabeça estabilizada e apoio calibrado após compressão. Restauradas sequências laterais idle e action_05 (9,10,11,10) do Classic. ArtExperiments/GrandpaV2 inclui backup, fonte, prévia, pack.ps1, encode.py e Validate.cs. 384 amostras PASS no Editor parado e Console 0/0. Classic, pool_gigi, silver e retratos preservados. Sem Play ou WebGL.

### 2026-12-18 — Tio, Fazendeiro e crianças da praça HD
Resources/BaseGameData e Reimagined/Town/Residents/Retail, bancos ozisan, nouhuko, miru e kiku. ImageGen com arte anterior de referência. Fazendeiro adulto de chapéu é interpretação nova em lugar da cópia do menino, inclusive no moinho, biblioteca e teatro. ArtExperiments/ResidentsV3 tem backups, fontes, pack.ps1 e encode.py --install por banco. Depois de instalar, rodar Tools/restore_child_native_motion.py para repor o salto de miru e kiku. Escalas 0,993–1,008. Quatro Validate.cs passaram em Editor parado (1536 amostras), Console sem erros/avisos. Classic e variantes de arcade/piscina intactas. Sem partida ou build.

### 2026-12-18 — Habilidades dos chefes Nyuel, Pulunpa e Manoeva
TowerGameController.BossAbilities, Movement e EnemyTheft. Regras novas a pedido do dono. Nyuel paga 2 MP ao preparar a linha fixa de até 5 casas, avança após os movimentos seguintes e resolve ataques físicos no caminho. Escolhas de implementação: alinhamento em oito direções, obstáculos encurtam a linha, recuo até casa livre. Rugido Feroz sorteia 40% por alvo em raio 4 com imunidades normais e intervalo 7. Manoeva troca com cópia viva própria aleatória a cada 5 turnos no máximo, sem MP.
Unity compilou. Editor parado Validation/BossMoves3/Validate.cs 25, NyuelBoss.cs 1300, BossAbilities.cs 1138 PASS incluindo troca com cópia gerada. Na cópia da regressão, expectativa de custo da Mandara adaptada a ConservedMpCost. Sem Play/build/saves. Falta observar ritmo e animação em partida. Graphify indisponível (uv), índice regenerado.

### 2026-12-18 — Salamander do Cristal de Fogo e escudo no ataque
SalamanderSpriteView e TowerGameController.ItemEffects: página Body de peças remontada em cinco vistas com duas metades refletidas, Fire e Attack mantidos, importação NPOT sem compressão ou mipmaps. Recortes e alturas inferidos da arte community instalada, sem sequência autenticada do disco. Atlas HD ImageGen em Reimagined/Monsters/Salamander com seis poses e três chamas. Direção por movimento/ataque relativa à câmera, impacto em coordenadas de mundo, troca de estilo e liberação de sprites. KohSpriteView.PlaceAttackShield: âncoras no pulso por preparação e fim de golpe em ambos os estilos, espelhamento e ordenação ajustados ao braço visível.
Editor parado, Unity compile e Console sem erros/avisos. Validation/Salamander/Check.cs PASS oito direções e impacto em ambos os estilos, check.png. Validation/ShieldAttack/Render.cs e Classic.cs, 24 poses por estilo, prévias inspecionadas. Graphify indisponível via uv, CODE_INDEX regenerado. Sem Play, saves ou build. Conferir em partida transição entre andar e atacar.

### 2026-12-18 — Chão, areia branca, ovos e Wreath
GroundItems e Inventory compartilham InventoryDescription, preservam itens desconhecidos e mostram cargas. Seletor da areia branca com título medido, linhas de 46, colunas de foco, ícone, nome, cargas e rodapé de cancelamento. BarryShop e MonsterShop usam o catálogo da loja de monstros em todas as vendas de ovos, pagando metade da compra. HomeResidents e TowerGameController mantêm a flag 22 em sincronia com home.wreath_pita_available (src/town/map/door.c). A Wreath oferece a despedida após assuntos especiais e entrega Pita nas duas manhãs em que diz “Aqui está”. Sacola cheia conserva a oferta. Esses encadeamentos são adaptações.
Unity compilou e Console 0/0. Validation/GroundFruitEggSand/Check.cs testou 112 ofertas (56 ovos), 21 ocupações, seletor com flags em memória em 12 ciclos e textos PT-BR OpenDyslexic 16/18 de 16 bolas com 98 cargas. Maior altura 32,75 em 42. Sem Play, gravação, captura das janelas ou diálogos completos. Graphify falhou no uv, índice atualizado.

## 2026-12-18 — Comando do Blume
SpeciesActions e SpeciesAbilities oferecem Lavagem cerebral em direção adjacente. Originais monster/blume/spawn_directional_particles_and_reset_actor.c e actor/state/toggle_attacker_target_status_pair.c. Custo base 16 MP, sorte do lançador e nível/4, PLAYER_SIDE por 16 turnos. ItemEffects usa a IA dos aliados temporários e restaura o CreatureState com posição e HP atuais. Excluir chefes e atores de roteiro é decisão do remake. Unity compilou, Console atual sem erros/avisos. Validation/BlumeCommand/Validate.cs passou no Editor parado com sucesso e resistência forçados, alvo vazio, MP e reversão após 16 ticks. Sem partida. Graphify indisponível (uv).

## 2026-12-18 — Mix Magic por magia e área
Validation/SpellCommands/Effects.cs ampliado para 102 casos (48 variantes x 2 rotas e 6 casos diretos). PASS no Unity parado, inclusive sala gerada, limite 7x7, linha e bloco. Validate.cs PASS. Documentation/FamiliarMagic.md atualizado. Sem alteração no runtime. Referências do projeto, sem comparação em emulador ou Play. Console atual limpo.
