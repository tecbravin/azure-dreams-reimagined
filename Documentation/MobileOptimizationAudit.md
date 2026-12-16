# Auditoria de otimizações mobile

## Implementação — 2026-12-14

As cinco prioridades da revisão abaixo foram implementadas e compiladas no
Editor6.6.7. Evidências e backups em `Validation/MobilePerformance/README.md`.
Nenhuma resolução de arte, configuração de heap, idioma ou regra de IA mudou.

1. `StreamedTextures`: mobile nativo/WebGL usa streaming assíncrono. As leituras
   locais passam pela admissão antes de `Resources.LoadAsync`, um pedido ativo,
   no máximo dois decodes pendentes, seleção por ranking/proximidade e uma cópia
   por frame. O frame da cópia não faz outro download-copy/decode/upload.
   Locais continuam independentes do catálogo remoto; prefetch intencional fica
   comprimido. Nenhum ganho de tempo de `LoadAsync` foi presumido.
2. `RetailTownResidentSpriteView` e entradas de bancos/cassino/prólogo usam
   leases também no carregamento do JSON, sem criar pins legados indiretos.
   Destruir/trocar banco solta o dono; desativar desanexa sprites antes de soltar.
   No mobile, moradores externos distantes e fora da câmera soltam a apresentação
   (>28unidades da caixa conservadora), com retomada imediata ao voltar à câmera
   ou até22unidades; a checagem de descarte usa250ms e a retomada não espera esse
   prazo. IA, objeto, colisão, comandos e relógio continuam. Cortes de cena que
   fazem preload legado intencional continuam protegidos pela regra anterior;
   isto não torna256MiB um teto rígido.
3. A última liberação remove `DecodeQueue`/`Decoding`/reserva se o job ainda não
   começou. Jobs ativos conservam a reserva até concluir/descartar. Carga local
   cancelada termina sem acessar `.bytes`; outros donos e waiters legados
   preservam o trabalho compartilhado.
4. `ActorVisualBudget` compartilha câmera/frustum sem criar arrays por consulta;
   residentes, monstros, depth e sombras evitam trabalho visual fora da câmera
   com margem conservadora. Residentes mantêm o relógio. `ActorSpriteDepth`
   cacheia âncora de móveis por posição/largura/câmera/layout/geometria e
   invalidação explícita de `TownInteriorScene`; nenhuma alteração de shader.
5. Paredes usam consultas locais ao HashSet com a comparação estrita anterior.
   Moradores usam buckets4u por lote síncrono de subpassos do jogador, construído
   depois dos empurrões, mantendo o teste preciso anterior. Fora desse lote
   (roteiros, slides, moto, consultas imediatamente após teleportes), a busca
   lê a lista atual. Atores inclinados ou enormes usam fallback linear;
   transições limpam referências do snapshot. As demais colisões não mudaram.

Validação no Editor parado:22.145 comparações diferenciais de colisão,52 checks
visuais/leases/cache,19 de IO local real,7 grupos de ownership/fila/ranking,
23+13+5 regressões de streaming e5 do prólogo. PreviewGPU da oclusão recupera
9.604pixels e os19.306pixels finais coincidem com a referência desobstruída.
Compilação sem erros; há1avisoCS0414 já existente em Inventory.cs. Sem
Play/build/saves ou perfil em celular. Falhas iniciais nas fixtures (distância
sintética do móvel e enumeração de Dictionary) foram corrigidas antes do PASS;
não eram falhas do runtime.

Medição disponível no Profiler: `Azure.Streaming.LocalLoad`, `LocalCopy`,
`DecodeStep`, `Upload`, `Azure.Town.CollisionSnapshot` e `CollisionQuery`.
Contadores internos de bytes/cópias/cancelamentos e snapshot de memória não
geram logs por frame. Ainda executar a rota equivalente em Android/iPhone,
fria/quente30/60FPS, P95/P99 e pico de memória para quantificar o ganho.

As oportunidades menores da segunda etapa (coordenação do carregadorPNG e
cache de geometria touch) continuam fora desta implementação das cinco
prioridades. A auditoria histórica a seguir descreve o estado anterior.

## Revisão atual — 2026-12-14, após ampliar o pacote base

Somente auditoria: nenhum código de runtime, resolução ou arte foi alterado.
O Editor estava parado; a fixture existente da fila órfã foi repetida com objetos
inativos e limpeza em `finally`. Console atual: zero erros/avisos e sem falha de
compilação. Não houve Play, build, escrita de saves ou perfil em aparelho físico.
Graphify CLI continua falhando com `uv trampoline failed to canonicalize script
path`; consulta ao índice oficial e inspeção dos consumidores supriram o mapa.

O pacote base agora contém 200 blobs DXT gzip (69.475.898 bytes, cerca de66,3MiB).
Esse é tamanho comprimido dos arquivos, não RAM ocupada nem tamanho final da
build. Estarem locais elimina essas transferências posteriores, mas continua
havendo leitura, cópia, conversão e upload quando solicitados. Não são todos
decodificados automaticamente na abertura.

O maior blob local atual tem1.036.212bytes (cerca de0,99MiB). A cópia antes da
admissão é por solicitação, seguida pelo cache comprimido mobile de8MiB; não é
uma cópia simultânea dos66,3MiB. Ao mover Prefetched para DecodeQueue o código
transfere a mesma array, sem uma segunda cópia managed nesse passo. O problema
a medir é o acúmulo de leituras/cópias no mesmo frame e sua ordem.

### Prioridade revisada

| Ordem | Problema confirmado no código | Mudança recomendada e cuidado |
|---|---|---|
| 1 | **Leitura dos atlas locais sem limite por frame.** `StreamedTextures.GetInternal:561..570` chama `ReadBaseGameBlob` antes de obter a reserva. Este usa `Resources.Load<TextAsset>`, acessa `.bytes` e descarrega o asset (`1170..1178`). `Pump:1092..1098` também pode processar vários locais no mesmo frame, em ordem inversa de inserção, sem passar por `NextPendingIndex`/prioridade por proximidade. Há orçamento total por bytes, mas ele não limita o tempo agregado dessas leituras/cópias. | Unificar os locais numa fila admitida **antes** da leitura/cópia, mantendo independência do catálogo remoto. Escolher por prioridade/proximidade e limitar trabalho local por frame; avaliar `Resources.LoadAsync` e espaçar também o acesso a `.bytes`. Não tratar LoadAsync como garantia de custo zero na thread principal. Sob pressão do cache comprimido, evitar carregar/reexpulsar o mesmo blob enquanto aguarda admissão. |
| 2 | **Retenção dos atlas dos moradores por chamadas sem dono.** `RetailTownResidentSpriteView.Reimagined.cs:33..52` usa `AssetMode.Load<Texture2D>`; `OnDisable` só remove eventos e `RetailTownResidentSpriteView.cs:365` destrói sprites/material, sem liberar uma lease de textura. O caminho legado marca `legacyPinned` (`StreamedTextures:547`) e `IsProtected:963` preserva geração atual/anterior. | Migrar os consumidores para leases por dono, liberadas quando o atlas não tem mais sprites/atores consumidores. Para moradores ainda ativos e distantes, só liberar após retirar suas referências visuais e prever recarga por proximidade. Não destruir texturas compartilhadas em uso. O orçamento256MiB não é um teto rígido enquanto há entradas protegidas. |
| 3 | **Conversão órfã continua enfileirada após desistência.** `CancelUnownedWait:948` remove Wanted/Pending, mas não DecodeQueue/Decoding. `NextDecodeIndex:1044` não exige Wanted. | Cancelar jobs ainda não iniciados e devolver suas reservas quando não houver consumidores. Job já ativo precisa concluir/descartar com segurança. Preservar consumidores compartilhados, prefetch intencional e solicitações legadas. |
| 4 | **Apresentação visual continua trabalhando para atores fora da câmera/parados.** `ActorSpriteDepth:153` recalcula âncora e propriedades; `FurnitureDepthAnchor:94` consulta câmera e superfícies. `ActorGroundShadow.SourceVisible:84` verifica active/enabled, sem frustum. `RetailTownResidentSpriteView.LateUpdate:214` continua selecionando direção/clip. | Medir cidade cheia e sala com muitos monstros; cachear profundidade com invalidação por câmera/posição/escala/geometria e suspender apenas apresentação fora da câmera do jogo. Manter IA, turnos e tempo de animação; atualizar imediatamente ao reaparecer. Não usar `Renderer.isVisible` isoladamente no Editor, pois outras câmeras também contam. Proteger correções recentes de oclusão/equipamentos. |
| 5 | **Colisão da cidade ainda percorre listas globais por consulta.** `TowerGameController.Movement.cs:268`, `TownPositionOpenCore`, percorre paredes e moradores. A grade incremental existente não substitui esse teste de volumes. | Usar uma seleção espacial antes do teste preciso. Comparar com o resultado atual para portas, cercas, móveis, moradores em movimento/teleporte e exceções de visitantes; medir antes de substituir. |

**Reprodução atual do item3:** `Validation/FluencyReview3/OrphanQueue.cs`,
resultado atualizado em `Validation/FluencyReview3/orphan-result.json`:
`queued=true`, `decoding=true`, `Wanted=false` depois de `ReleaseOwnerPath`.
Isso comprova trabalho pendente sem dono; não mede milissegundos desperdiçados.

### Segunda etapa / oportunidades menores

- Coordenar as imagens PNG de `TowerGameController.StreamedMedia.cs` com o
  carregador HD: o cache128MiB/24entradas e `LoadImage` síncrono continuam
  separados. Os38PNGsClassic recém-embutidos também passam por esse decoder;
  retratos HD já resolvidos por DXT não ocupam automaticamente ambos os caches.
- Cachear limites dos controles (`MobileControlsOverlay:628/638/660`) quando
  layout/safe area/visibilidade não mudaram. `Update:747` ainda interpola e
  atribui transform/cor do direcional sempre que a imagem existe, inclusive
  quando o grupo está oculto ou o visual já repousou. Ganho esperado menor,
  ainda não medido; preservar resposta imediata ao toque.

### Próximo experimento verificável

Primeiro instrumentar duração/bytes das leituras locais, cópias, decode e upload,
além de atlas retidos por donos/legado e bytes de jobs descartados. Usar counters
ou ProfilerMarkers, sem logs por frame. Rodar a mesma rota fria/quente em Android
e iPhone: abertura, cidade cheia, entrada/saída rápida de interiores, diálogos,
torre; comparar30/60FPS, P95/P99 e pico de memória após várias repetições.
Depois implementar os itens1..3 e repetir a rota. Sem essa medição, não atribuir
um ganho percentual nem garantir ausência de travadas.

Não reduzir resolução das artes, heapWASM, cache ou qualidade global às cegas.
Render scale mobile, decode em fatias, prioridade dos downloads, leases dos
interiores/exteriores e FPS30/60 já existem. A revisão abaixo é o registro
histórico de12/12; seus números de linha e indisponibilidade do Editor se
referem àquela data.

## Auditoria anterior — 2026-12-12

Auditoria de código/configurações, com foco no navegador móvel. Android/iOS
nativos não devem herdar conclusões específicas do heap WebAssembly. Sem
alterações de runtime, Play, builds ou saves. Editor/Pipeline indisponível e
comando unity ausente; não há medição nova de FPS, P95/P99 ou memória em aparelho.
Graphify CLI falhou com uv trampoline; índice e código local foram usados.

## Prioridades com a mesma arte e resolução

| Ordem | Oportunidade | Evidência atual | Validação necessária |
|---|---|---|---|
| 1 | Cancelar conversões ainda na fila quando ninguém mais precisa delas | StreamedTextures.cs:734 CancelUnownedWait remove Wanted/Pending e aborta Inflight, mas deixa DecodeQueue/Decoding. NextDecodeIndex:830 e PumpDecode:1001 ainda podem escolher o trabalho. FluencyReview3 já reproduziu esse estado; continua no código atual. | Sair rapidamente de um interior antes do decode começar; confirmar que não há conversão/upload sem dono. Preservar consumidores compartilhados e jobs ativos. |
| 2 | Coordenar orçamento e uploads dos dois carregadores de imagens | StreamedTextures.cs:192 usa256MiB no mobile; TowerGameController.StreamedMedia.cs:16 mantém outro limite de128MiB/24imagens. LoadPortrait:138..171 executa LoadImage síncrono após download, fora das reservas/fatias do carregador HD. | Medir uso simultâneo e picos de conversão; compartilhar contabilização/admissão e coordenar PNGs concluídos por frame. Não reduzir cache às cegas a ponto de repetir downloads durante uma fala. |
| 3 | Reduzir atualização visual de atores fora da câmera e reprocessamento de atores parados | ActorSpriteDepth.cs:153..224 atualiza hierarquia/âncora/MPB; FurnitureDepthAnchor:94 consulta Camera.main e percorre superfícies. ActorGroundShadow.cs:84 testa enabled/active, não visibilidade da câmera; RetailTownResidentSpriteView.cs:214 e MonsterTurnSpriteView.cs:548 também calculam apresentação sem gate por câmera. | Medir cidade cheia/andares com muitos monstros. Compartilhar câmera, cachear âncora com invalidação e suspender apenas apresentação fora da câmera, incluindo sombra. Manter IA, turnos, colisões e relógio de animação; forçar refresh ao reaparecer. |
| 4 | Consultar colisões da cidade por região | TowerGameController.Movement.cs:268..300 ainda percorre _walls e _townPeople por consulta. O cache incremental de células já existe, mas não substitui o teste dos volumes. | Índice espacial preservando larguras, rotações, alturas, teleportes e exceção do par de visitantes. Comparar resultados com a busca atual e medir custo durante movimento. |
| 5 | Evitar recalcular limites dos controles quando o layout não mudou | MobileControlsOverlay.cs:597..618 consulta Canvas e transforma quatro cantos por alvo; CompactMobileLogBounds em TowerGameController.cs:1918 usa o cálculo. Update:717 anima o pad mesmo com Canvas oculto. | Cache por resolução/safe area/layout/canhoto/tamanho/visibilidade; manter hitboxes corretas. Encerrar interpolação do pad em repouso e não atualizar o visual oculto. Ganho provavelmente menor que os itens anteriores. |

Os caminhos acima são confirmados por leitura do código. Seu custo e o ganho de
cada mudança ainda precisam de perfil em aparelho. A reprodução EditMode da fila
órfã é da auditoria anterior, não foi repetida nesta sessão.

## Memória: limites não são RAM total

Os limites nominais256+128 somam384MiB, mas não são uma medição de uso conjunto:
os PNGs plain são fallback e outras imagens; retratos com blob HD passam primeiro
por StreamedTextures (StreamedMedia.cs:104..116). Entradas ativas protegidas podem
ultrapassar o orçamentoHD, e os buffers temporários são outra parcela. Não somar
esses números ao heap e chamar o resultado de RAM real, pois são domínios com
sobreposição e cópias dependentes da plataforma.

Register (StreamedTextures.cs:1141) contabiliza RGBA32 de software como4xDXT5 ou
8xDXT1. Essa expansão em GPUs sem suporte DXT já é reconhecida pelo código;
não é uma duplicação nova a corrigir. Prioridades, reservas e conversão fatiada
já existem. Evitar preloads descartáveis e ampliar leases por consumidor são
caminhos para limitar retenção sem reduzir resolução nem destruir arte visível.

ProjectSettings.asset:590..595 configura heapWebGL inicial512MB, máximo2048MB,
crescimento geométrico20% e cap96MB. Rever a configuração após medir abertura,
cidade, torre e transições; não reduzir teto ou heap inicial arbitrariamente.
Esses valores são heapWASM configurado, não RAM observada. A documentação da
Unity recomenda dimensionar o inicial pelo uso típico em navegadores móveis:
[Memory in Unity Web](https://docs.unity.com/en-us/engine/6000.5/manual/platform-specific/webgl/develop/memory)
e define as opções em
[Web Player settings6.6](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/webgl/develop/class-player-settings-web-gl).

## O que já está otimizado / hipóteses descartadas

- FPS30padrão, opção60; resolução limitada em runtime no mobile e sem supersampling2x em modo nativo. A escala2 salva no asset não prova renderização2x no celular (UrpRenderScale.cs:75..108).
- AO começa desligado em web/mobile (PostProcessingController.cs:128..130).
- Decode já prioriza área/Wanted/proximidade, tem reservas por bytes, fatias adaptativas e backpressure; interiores/exteriores já têm leases. Não repropor isso como se faltasse.
- URP global tem m_RequireDepthTexture=0 e m_RequireOpaqueTexture=0. Mobile usa WaterQuality1. Não foi confirmada cópia global de cor desnecessária; depth ainda é necessário para efeitos que o pedem.
- HDR está permitido no asset e na câmera da cena. Desligá-lo é candidato a teste de GPU, mas pode mudar bloom/cores. Não é a primeira recomendação para preservar a aparência, nem um ganho medido.

## Como medir antes/depois

Em Android e iPhone físicos: abertura fria/quente, cidade com movimento perto dos
moradores, entrada/saída rápida de construções, diálogo com troca de retratos,
entrada na torre e sala com muitos monstros. Registrar tempo até textura visível,
quadrosP95/P99, pico de heap/recursos gráficos/buffers de conversão e comportamento
após repetir a rota. Separar30e60FPS. O simulador ajuda a conferir UI, mas não
substitui a medição do hardware móvel.
