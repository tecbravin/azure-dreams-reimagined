# Supersamplagem, bloom e outros efeitos — revisão (2026-12-17)

**Os 7 itens foram aplicados no mesmo dia**; as seções abaixo descrevem o estado anterior.

| Item | O que mudou | Conferência (`Validation/PostFx/Validate.cs`) |
|---|---|---|
| 1 | HDR de 64 bits em computadores, escolhido por `UrpRenderScale` em Play; celular segue em 32 | valor não conferido em Play |
| 2 | Passada `Depth Reduce`: profundidade da superfície mais próxima e névoa média por pixel da grade | imagens revisadas; cintilação só se vê em movimento |
| 3 | `Area Downsample` (média exata) quando a razão não é 2:1; 1200p agora usa cena de 2400 linhas (4x4) | erro máximo em 1440p: 41 antes, 1 agora |
| 4 | `Gather` + `Finish`: cena com pixels nítidos, bloom somado na resolução da tela; celular, modo Nativo e quantização retrô usam a passada única | `lamp-240.png`, `lamp-480.png` |
| 5 | `TowerGameController.WaterView.cs`: cópias só com água no campo de visão; efeitos não pedem mais a cópia de profundidade | imagem idêntica sem as cópias |
| 6 | A última redução já escreve na grade | erro <= 1 em 1080p |
| 7 | `m_RenderScale: 1` no asset | lido no Editor |

Ganho de tempo não medido. Bloco claro de 8x8 no canto com água: **corrigido**. A cópia de profundidade era pedida pela passada de pós-processamento e saía depois de a água ser desenhada; a opção da câmera que a adiantava só valia no quadro seguinte. Agora `SceneCopyPass` (logo após os opacos) pede as cópias no mesmo quadro. No jogo, a câmera já tem essa opção: o efeito antigo se limitava ao primeiro quadro. `Validation/PostFx/WaterFrames.cs`.

 Arquivos: `URP/UrpRenderScale.cs`, `URP/AzurePostProcessFeature.cs`, `Rendering/PsxLowResRender.cs`, `Shaders/AzureURPPostProcess.shader`, `Settings/URP/AzureDreams_URP.asset`.

## Qualidade

1. **Perda de tons claros (confirmado por cálculo, `Validation/PostFx/hdr-levels.js`).** O projeto usa espaço gamma e HDR de 32 bits (`B10G11R11`). Entre 128 e 255 sobram 33 de 128 níveis de azul e 65 de 128 de vermelho e verde. A imagem final também passa por esse formato, e o dither atual (±1/255) é menor que o degrau do azul (4/255). Efeito provável: faixas em céu, brilhos e degradês. Correção: HDR de 64 bits no PC (`m_HDRColorBufferPrecision: 1`); dobra o tamanho desses buffers, por isso manter 32 bits no celular até medir.
2. **Oclusão, névoa e desfoque leem um só ponto da profundidade** em alta resolução, enquanto a cor é a média de 4x4 ou mais. Pode cintilar nas bordas. Correção: reduzir a profundidade uma vez para a grade baixa e usar essa cópia; a oclusão também deixa de fazer ~25 leituras por pixel numa textura 4K.
3. **Supersamplagem desigual em algumas telas.** 1080p e 4K fazem média 4x4 exata. Em 1440p são 3x3 amostras com pesos desiguais (a etapa 720 -> 480 usa uma leitura bilinear), e em 1200p são só 2x2. Correção: passada de média que aceite razão 3:1.
4. **Bloom é somado antes da ampliação**, então o brilho fica em blocos, mais visível em 240p. Dá para somá-lo depois, como já é feito com o brilho dos itens raros. Muda o visual: decisão do dono.

## Custo

5. **Cópias em tela cheia em todo quadro.** `WaterQuality` é 2 (1 no celular e no Clássico) mesmo sem água à vista, o que pede cópia da profundidade e, no Redesigned do PC, da cor. Correção: pedir só quando houver água visível (o brilho dos itens raros continua pedindo a profundidade). Oclusão e névoa já leem a profundidade final, sem precisar da cópia.
6. **Passada repetida.** Quando as reduções 2:1 chegam exatamente à grade (1080p, 4K), a imagem é copiada outra vez no mesmo tamanho. Correção sem mudança visual: escrever a última redução direto no destino.
7. **Escala de renderização gravada como 2 no asset** (era 1; mudou no commit 01fadecd). O jogo ajusta o valor em cada quadro quando a câmera tem `PsxLowResRender`; só afeta o que for desenhado sem ela. Correção: voltar para 1.

## Tempos (aproximados)

RTX 3060, cidade, 1080p em modo 480p (cena em 4K): tudo ligado ~3,0 ms; só a grade baixa, sem efeitos ~2,2 ms; só a cena ~0,7 ms. O ruído é alto (tirar etapas às vezes "aumentou" o tempo), então não servem para comparar efeitos entre si. O que indicam: o custo está mais em reduzir e ampliar a imagem 4K do que em bloom e oclusão. Celular não medido.

A segunda versão do teste derrubou o Editor (17:24, `Crash_2026-12-17_202438691`); causa não identificada.

## Sem problema encontrado

Cadeia do bloom, compressão dos realces, FXAA só sem supersamplagem, limites do celular (no máximo 2x a grade, sem oclusão) e brilho dos itens raros em resolução de tela.

## Ordem sugerida

6 e 7 (sem mudança visual), 1 (PC), 5, 2 e 3. O 4 depende de aprovação do visual.
