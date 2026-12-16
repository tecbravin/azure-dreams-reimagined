# Tempo de carregamento — revisão de 15/12/2026

Auditoria inicial estática, após as otimizações de performance. A implementação posterior está registrada ao fim deste documento. O status do conector passou de indisponível para conectado no fim da revisão, mas os comandos de Editor ainda não apareceram nesta sessão; não houve Play, build, perfil nem medição de segundos/FPS. Índice consultado; Graphify query falhou no uv trampoline. Foram considerados os caches e a pré-carga já existentes.

## 1. Perfil de trabalho para transições cobertas — prioridade alta

**Evidência:** `StreamedTextures.cs:1196,1324,1368,1395–1445,1528–1534`. A fila local tem uma carga ativa, marca início/cópia em quadros separados, e Pump retorna após copiar. Um worker de descompressão e um job de decode por software são processados por vez. O orçamento do software é 4 ms parado a60FPS ou6 ms a30FPS; uploads têm intervalo16ms parado/200ms em movimento. `_localRequest.priority = -1` é usado também para uma requisição local necessária à cena, em :1365–1368. Não existe nessa política um estado explícito de tela totalmente coberta.

**Proposta:** um escopo de carregamento coberto, adquirido pela transição e liberado em finally, com prazo e validade da geração. Somente enquanto a cobertura estiver totalmente opaca, priorizar o pedido necessário e permitir orçamento maior de decode/mais de uma etapa barata por quadro, com limite de tempo. Restaurar imediatamente os limites atuais ao revelar a cena; movimento/input devem manter o perfil econômico. Compartilhar esse sinal com PNGs para evitar dois trabalhos pesados concorrentes.

**Limites:** não remover reservas de memória, cancelamento de órfãos, proteção de leases, prazo de2s ou fallback local existentes. `Apply`/upload individual ainda pode bloquear; aumentar orçamento sem aferir CPU/GPU pode piorar resposta ao cancelar. Medir `Azure.Streaming.LocalLoad/LocalCopy/DecodeStep/Upload`, tempo coberto e picoRAM em30/60FPS. Limites por quadro são confirmados; impacto total ainda não medido.

## 2. Reaproveitar preparação estática da cidade — prioridade alta para retornos repetidos

**Evidência:** `Interiors.cs:199–207` destrói a geração ao adotar uma sala; `LeaveInterior:543–570` chama EnterTown. `TowerGameController.cs:915–916` faz ClearGenerated/BuildTownMap. `RetailTown.cs:139–199` instancia o modelo, reassocia materiais, reaplica construção, chão/flores/solo/caule/vegetação, portas e três correçõesUV. `TownNaturalVegetation.cs:24–35` relê o catálogo e recria materiais; a geometria natural também é reconstruída. O índice de paredes já tem guarda/cache (`RetailTown.cs:400–405`) e não deve ser descrito como parse repetido.

**Proposta:** começar pelo catálogo de vegetação e resultados imutáveis de correções de malha, mantendo cache limitado por versão de construção e estilo. Depois avaliar malhas estáticas preparadas/geradas no Editor. Deixar moradores, eventos, portas e posições como estado vivo. Evitar manter toda a cidade ativa por baixo do interior, o que aumenta memória e custo de cena.

**Limites:** construção da fonte/casa, remoção do poço, janelas, cores e Classic/HD precisam invalidar as partes afetadas. Não compartilhar malha mutável entre instâncias sem cópia. Medir instanciamento, correçõesUV, geração de plantas e GC em ida/volta repetida pela mesma porta, com e sem mudança de construção.

## 3. Compartilhar metadados de animação dos moradores — prioridade média/alta

**Evidência:** `RetailTownResidentSpriteView.cs:88–113` desserializa o JSON da Bank e cria todos os Sprites em cada Awake. `RetailTownResidentSpriteView.Reimagined.cs:52–74,97–112` reconfigura ao chegar HD/trocar estilo ou retomar uma lease suspensa. O cache de texturas/leases e os metadados offline de altura já existem; eles não evitam essa reconstrução de Bank/clipes.

**Proposta:** cache limitado de Bank validada por identidade/revisão do TextAsset e layout/estilo, compartilhando somente dados imutáveis. Avaliar separadamente um cache de sprites por atlas/pivôs/PPU/escala, com contagem de referências: a view hoje destrói os próprios Sprites ao suspender, portanto compartilhar sprites sem mudar a propriedade seria incorreto. Começar pelo JSON é menor e mais seguro.

**Limites:** manter ticks e estado da animação por instância; não reter atlas através do cache de Bank. Regeneração de JSON, reload de domínio e troca de estilo invalidam o cache. Validar dois moradores do mesmo banco, suspensão/retorno e trocas Classic/HD. Medir parse e Sprite.Create separadamente, antes de decidir implementar o cache de sprites.

## 4. Preparar os recursos exatos antes do primeiro uso — prioridade média

**Evidência:** `AssetMode.cs:83–88` oferece LoadAsync para recursos embutidos; `AssetMode.LoadLocal` e `WebDeferredResources.Load:125–140` ainda podem usar AssetBundle.LoadAsset síncrono no primeiro acesso. `FirstFloorPreload.cs:120–151` carrega itens embutidos em sequência, espera streaming ficar livre e movimento parar antes de começar; uma vez iniciado, o IO não é interrompido pelo movimento. `MemoryTrim.cs:17` chama carga síncrona de quatro bancos do Koh por transição (`HitchPreload.cs:46–56`). Essas escolhas evitam a trava LockPersistentManager já observada durante caminhada e não devem ser revertidas indiscriminadamente.

**Proposta:** preparar a lista exata de recursos da próxima cena durante vídeo/diálogo/transição, promovendo requests em andamento quando se tornam necessários. Reservar uma janela coberta para os bancos síncronos do Koh e aferir se podem ser preparados antes sem reintroduzir a disputa do carregador. Para a torre1, priorizar o layout realmente escolhido quando já conhecido, sem adiantar RNG. Preparar o pacote não garante que cada asset já foi desserializado.

**Limites:** não voltar a carregar todos os interiores ou12bancos durante a caminhada. Não aumentar concorrência se a RAM não comportar. Comparar primeira entrada versus repetição e versão fria/quente da cache HTTP.

## Candidatos secundários / condicionais

- `WebDeferredResources.Enabled:40–56` lê/desserializa o índice completo no primeiro uso. Medir antes de fragmentar ou mudar formato; antecipar a inicialização pode reduzir a pausa da primeira interação, mas não elimina o trabalho total.
- `TownInteriorScene.OnEnable:310–330` desserializa e transforma a geometria; `TownInteriorScene.Obstacles.cs:16–33` pode desserializar a fonte novamente na primeira LowObstacleTop. Reaproveitar uma representação original imutável ou pré-calcular obstáculos evita repetição. O OnEnable altera os vértices/UVs, então não reutilizar seus arrays transformados aplicando espelhamento duas vezes.
- `ProloguePreload.cs:108–175` só tenta aquecer o primeiro filme após dois grupos de elenco, esperas de ociosidade e fila de arte. Se o jogador avançar rápido, a fase do anjo pode terminar antes. A limitação ao primeiro filme já foi implementada; nova questão é a ordem/prioridade e se o cacheHTTP desse GET é reutilizado pelo VideoPlayer/Range. Medir Network antes de antecipar o download para evitar tráfego duplicado.

## O que já foi feito / não tratar como nova pendência

Carregamento aditivo começa durante o fade; prontidão de superfícies aguarda no máximo2s com fallback. Leases, orçamento/cancelamento, pré-carga próxima da cidade e espécies do próximo andar, worker WebGL, decode fatiado e pacote base dos recursos solicitados já existem. Não proponho mover os residentes/água/árvores novamente para StreamingAssets: foram colocados no pacote base por decisão do dono. Também não proponho cortar fades de roteiro ou animações para falsificar redução de carregamento.

## Plano de medição e ordem

1. Instrumentar tempo total por fase (IO, descompressão, decode, criação, upload, prontidão) e obter baseline30/60FPS, fria/quente, primeira/repetida. Não dirigir a partida do dono; usar fixtures isoladas ou captura feita pelo dono.
2. Implementar perfil coberto com limites e comparar tempo total/P95/P99/picoRAM, falha de rede e cancelamento.
3. Cache de Bank/catálogos; em seguida cache/preparação de malhas estáticas com invalidação.
4. Ajustar promoção e pré-carga exata com evidência de primeiro acesso, mantendo o orçamento e sem antecipar RNG.

Sem perfil de player, as prioridades acima se baseiam na quantidade de trabalho confirmada e na frequência do caminho, não em ganho quantitativo provado.

## Implementado — 15/12/2026

As quatro prioridades receberam mudanças concretas:

1. `LoadingWorkBudget` e `TowerGameController.LoadingBudget`: probe vivo da cobertura opaca, vinculado ao controlador e liberado no OnDisable/SubsystemRegistration. O perfil cobre portas, retorno, transições do prólogo, entrada e espera opaca do elevador. Nunca usa apenas input bloqueado como sinal. Expira após30s contínuos se uma flag ficar obsoleta; não mantém o jogo esperando. Orçamento compartilhado8ms a60FPS/12ms a30FPS; o tempo de uma operação nativa individual não é preemptível. `StreamedTextures` pode combinar cópia local/início do próximo IO/decode ou cópiaHTTP/decode dentro desse tempo, mantendo uma cópia por quadro e no máximo um upload; PNGs conservam a exclusão de trabalho pesado e consultam o mesmo relógio. Prioridade do IO local necessário sobe para0 coberto e volta a-1 mesmo se outro recurso tiver reivindicado o quadro. Pausas de upload/movimento são ignoradas apenas sob cobertura real. Leases, cancelamento, admissão e orçamento de texturas permanecem.
2. `TownStaticPreparationCache`: catálogo de80 plantas e malhas procedurais por índice, geradas somente após IsBuiltLot liberar a planta. Malhas de origem ficam em cache até8MiB estimados, sem referências de materiais/atlas/GameObjects. Elas são só inputs síncronos de CombineMeshes; a cena recebe outputs independentes registrados na geração normal. Peças acima do teto continuam temporárias e caller-owned. Troca de catálogo/estilo, reimport, reload e novo domínio invalidam. A reconstrução da cena continua respeitando construções vivas; não compartilha malhas de fachada mutáveis nem resultadosUV sem identidade confiável.
3. `RetailTownResidentSpriteView.BankCache`: LRU de96 bancos/2MiB estimados, somente Bank/clipes/medidas managed, weak reference para TextAsset. Chave GetEntityId().GetHashCode com confirmação ReferenceEquals impede falso hit por colisão/reuso. Parse só no miss; fonte reimportada e SubsystemRegistration limpam. Sprites, tempo, direção e estado continuam por view; metadata opcional de altura inválida mantém fallback visual.
4. `TowerGameController.DestinationPreload`: prepara os6 recursos comuns de entrada da torre (geometria, tabela/atlas dos tiles, água, mapa/atlas de itens) atrás da cobertura já desenhada. Requests são promovidos; não escolhe layout, não adianta RNG nem outras salas. Aguarda no máximo0,75s dentro da graça existente de2s, cujo prazo é compartilhado com PlayTowerArrival em vez de somar outra espera. Recursos concluídos ficam referenciados até a construção; finalmente/OnDisable limpam o hold. Destino cancelado/desativado não começa novos requests nem ativa o trigger. O prefetch próximo dos interiores e LoadSceneAsync durante fade já forneciam a rota exata das salas; continuam usando essa rota.

Validação: Unity6000.6.7f1/CLI1.3.0 recompilou0erros/0avisos; Console atual compilationFailed=false/0erros/0avisos. Editor parado, sem Play ou saves:819 verificações de JSON Unity, identidade/LRU/budget/reset, igualdade dos vértices/triângulos da vegetação, independência do output combinado e clock/vida do orçamento. Todos221JSONs de moradores aceitos; cache terminou96entradas/721110bytes. Harnesses standalone:37 contratos de cobertura/deadline/cancelamento,10 cacheBank e testes de cachevegetação/8MiB PASS. As primeiras compilações identificaram APIs obsoletas e uma expressão mal fechada, corrigidas antes da validação final. Evidências em `Validation/LoadingTime/`; essa pasta continua ignorada peloGit conforme política existente. Índice atualizado551C#; Graphifyquery/update continua falhando no uv.

Pendente medir percurso completo frio/quente em WebGL/mobile (tempo total, P95/P99, GC, picoRAM), verificar cancelamento/troca de estilo em partida e aferir ganhos em segundos. Nenhum build, partida do dono ou alteração de arte/configuração/save nesta tarefa.

Adicional final: PumpContracts.cs extrai o Pump de produção;8checksPASS para cópia local+HTTP simultânea, um upload, fase visível/coberta, limite de tempo e restauração de prioridade mesmo com PNG já reivindicando o quadro. Compilação Unity e Console final repetidos após esse ajuste:0erros/0avisos.
