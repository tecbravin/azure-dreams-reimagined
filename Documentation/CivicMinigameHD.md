# Canteiros, pontes e jogos HD

Implementação de 2026-12-01, somente Redesigned. Fontes, referências visuais, inventários UV e arte gerada ficam em `ArtExperiments/CivicMinigameHD`.

## Arte e origem

- 30 atlases de 1024²: superfícies da roleta e casas de aposta, alavanca e símbolos do caça-níquel, pontes de pedra, canteiros e superfícies adjacentes, emblema e halteres do ginásio.
- Três moedas de 512² e textura de esmalte verde de 512² para a bola viva do boliche. A bola conserva os olhos, tamanho e física; a superfície HD usa esfera suave 64×32.
- Os motivos HD foram gerados com imagegen usando os recortes nativos como referência. A instalação conserva layout UV, alpha nativo e pixels HD anteriores fora das áreas selecionadas. Cores CLUT são transferidas das fontes. Não são extrações originais.
- As pontes foram identificadas por triângulos e coordenadas reais de `Monsbaiya.obj`: transformação `(64-64*x,64*y,64-64*z)`, quatro ilhas UV de 32², 150 faces correspondentes no catálogo da cidade. A seleção de canteiros usa proximidade de flores e altura, uma inferência geométrica registrada em `planter-inventory.json`; os candidatos incluem bordas, terra/raízes e superfícies adjacentes.
- Fontes Classic não são sobrescritas. `installed-manifest.json` registra hashes, recursos, 50 patches e 34 aliases da cidade. Isto cobre os elementos selecionados; não afirma que todo objeto do jogo já tem arte HD.

## Runtime

`MinigameTextureBinding` atualiza texturas após mudança de estilo ou conclusão do streaming. Moedas usam pixels por unidade iguais à largura da textura, conservando o tamanho no mundo entre 16² e 512².

`TowerGameController.CasinoHdArt.cs` desenha os rolos na densidade 1× (256²) ou 4× (1024²), mantendo offsets e scroll em unidades nativas. Faz leitura GPU de texturas comprimidas sem exigir Read/Write. `TownInteriorScene.InteriorObjectStyleRefreshed` é emitido após atualizar os materiais; o cassino aplica então sua textura animada. Alterar estilo não reinicia rolos ou prêmio. A fonte nativa vem do cache original do interior, mesmo quando o material já mostra HD.

`BowlingBallHdView` alterna malha/material próprios e restaura os originais no Classic. Não altera colisores ou regras dos jogos. A roleta mantém as cores nativas das apostas.

## Ferramentas e streaming

1. `Tools/prepare_civic_minigame_hd.py` e `map_civic_planters.py`: referências e usos UV.
2. `Tools/install_civic_minigame_hd.py`: aplicação e backups, sem modificar fontes Classic.
3. `Validation/CivicMinigameHD/Import.cs`: importação e aliases do catálogo.
4. `Tools/stream_civic_minigame_hd.py`, seguido de `--archive`: converte somente os 15 atlases de cidade/caça-níquel desta tarefa; mantém PNG e .meta pareados no arquivo `Validation/HdMove`. O wrapper corrige a orientação bottom-up de dados Unity apenas nesses blobs; não muda o encoder/carregador compartilhado de Claude.
5. `Validation/CivicMinigameHD/RefreshStreamed.cs`: invalida somente o cache desses recursos.
6. `Tools/check_civic_minigame_hd.py`: hashes nativos, alpha, pixels externos, checksums e tamanho de todas as cadeias mip DXT5.

Demais texturas pequenas de minigames continuam em Resources. O problema de orientação de outros blobs da migração compartilhada está registrado separadamente no HANDOFF.

## Validação

Evidências em `Validation/CivicMinigameHD`: testes dos rolos, props, capturas GPU de objetos e pontes/canteiros, verificação offline e compilação/Console. Execução exclusivamente fora do Play, com objetos isolados e restauração do estilo sem salvar preferências. Build/primeiro download WebGL não são cobertos por esses testes do Editor.

Resultados: 30 atlases/50 patches e quatro props passam em hashes/alpha/preservação externa; 15 blobs passam em checksum, cadeia mip e comparação GPU de orientação contra PNG. Sete modelos nativos, três moedas através de quatro trocas e restauração da bola passam. Os rolos passam em 18 casos de escala/scroll/clipping, leitura GPU, dimensão do canvas por estilo e preservação do estado/prêmio. `slots-window-*.png` mostra o recorte do atlas animado real; `props-roulette-top-*.png` mostra a roleta pelo lado superior. Compilação sem erros; Console sem erros atuais, com warning preexistente UAC0005 em `PipelineDisconnectedResponseTests.cs`.

A captura completa da cidade também expõe superfícies vizinhas incorretas (água/laterais de ponte) em recursos HD anteriores. O diagnóstico `RenderTownIsolated.cs` recompõe temporariamente só os 14 atlases/17 patches de cidade desta tarefa sobre os pixels nativos. As demais alterações da migração continuam registradas separadamente no HANDOFF; não foram substituídas silenciosamente por esta instalação.
