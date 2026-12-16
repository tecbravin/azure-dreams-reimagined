# Terceira revisão de fluidez — 2026-12-11

Auditoria concluída; as oportunidades abaixo ainda não foram implementadas. Não há medição de FPS, P95/P99 ou memória em aparelho.

| Prioridade | Oportunidade | Evidência e próximo teste |
|---|---|---|
| Alta | Remover conversões enfileiradas cujo último consumidor desistiu | `StreamedTextures.CancelUnownedWait` retira Wanted, mas mantém DecodeQueue/Decoding. A conversão só descarta o resultado ao terminar. Fixture EditMode `Validation/FluencyReview3/OrphanQueue.cs` reproduziu fila e marca Decoding restantes, sem Wanted. Cancelar somente jobs ainda não iniciados, preservando outros consumidores, aliases e reservas. |
| Média | Buscar colisões da cidade por proximidade | `Movement.TownPositionOpen` percorre paredes e moradores a cada consulta/subpasso. A atualização incremental de células já existe, mas não elimina essa busca global. Medir cidade cheia antes de adicionar índice espacial, preservando volumes e alturas. |
| Média | Recalcular âncora de profundidade apenas quando necessário | `ActorSpriteDepth.FurnitureDepthAnchor` consulta câmera e superfícies de móveis em LateUpdate. Cachear dependências de posição/câmera/escala/geometria, mantendo efeitos dinâmicos. Exige regressão visual de oclusão. |
| Baixa | Expulsão parcial em outros três caches de texto | `InventoryLayout.CachedTextHeight`, `CachedTextSize` e `InventoryFittedStyle` ainda limpam o cache inteiro em 4096 entradas. O cache CrispFit já usa LRU. Medir frequência do limite antes de alterar. |
| Média | Coordenar uploads dos retratos PNG de fallback | `StreamedMedia.LoadPortrait` faz LoadImage síncrono após download; duas conclusões podem coincidir com upload HD. Retratos HD já tratados por StreamedTextures não usam esse caminho. Medir picos de diálogo e compartilhar admissão por frame. |

A reprodução da fila órfã confirmou trabalho dispensável, não um ganho de desempenho quantificado. Testes feitos sem Play, sem saves e sem build. Nenhuma dessas cinco otimizações alterou o runtime nesta auditoria.
