# Auditoria de performance mobile — terceira revisão (2026-12-14)

Auditoria estática após as cinco otimizações mobile e a revisão adicional de
14/12. Não alterei runtime nem configurações, não rodei Play/build e não medi em
aparelho. O Graphify MCP consultado está indexado no commit `70b42df` (11/12),
anterior às mudanças atuais; `graphify query` no terminal falhou com
`uv trampoline failed to canonicalize script path`. Por isso, confirmei os
candidatos abaixo no código atual e no `CODE_INDEX.md`.

## Candidato novo

| Prioridade | Evidência atual | Oportunidade | Como validar |
|---|---|---|---|
| Média/alta em cidade densa | `TowerGameController.Movement.cs:170` abre um lote de colisão para os subpassos do movimento. Cada consulta passa por `TownPositionOpenCore` (`:270`); mesmo com paredes e moradores indexados, `:293-296` percorre todas as portas de fachada e todos os prédios. O custo se repete para os testes X/Z de cada subpasso. | Criar índice espacial para portas e footprints de prédios estáticos, atualizando-o somente quando `BuildTownMap`/interior mudar. Manter o teste preciso dos candidatos locais e um fallback para geometrias grandes. | Contar candidatos/testes e cronometrar `TownPositionOpenCore` numa rota fixa com a cidade carregada, em várias densidades. Comparar estado antigo/novo e resultado de colisão para as células de porta, parede, cerca e fachada. |
| Média, condicional ao volume de NPCs | `BeginTownCollisionBatch` reconstrói o snapshot no início de cada chamada de movimento (`TownCollisionBudget.cs:25-38`), varrendo `_townPeople`, limpando e repovoando os buckets. O índice elimina a varredura global por subpasso, mas ainda existe uma varredura global por chamada de movimento. | Se o marcador `Azure.Town.CollisionSnapshot` representar uma parte relevante do frame, manter os buckets entre passos e atualizar cada NPC quando ele andar, teleportar, surgir, desativar ou for removido. A mudança precisa respeitar mutações síncronas de empurrão e roteiro. | Observar duração e frequência do marcador em cidade cheia; depois comparar contagem de NPCs processados por passo e regressões para spawn/teleporte/empurrão/saída de ator. Sem dados, não substituir o snapshot atual. |

## Candidato pequeno

`TowerGameController.Update` chama `RefreshMobileInput` por frame (`:575`). Os
setters do overlay em geral ignoram estados iguais, então não há evidência de
que essa atualização inteira seja cara. Ainda assim,
`RefreshMobileBikeButton` consulta `TownSaveVariables.GetInt` a cada chamada
(`TowerGameController.MobileInput.cs:210-215`, `TownSaveVariables.cs:38`), que
chega a `PlayerPrefs.GetInt`. Memorizar a compra da moto e invalidar o valor
somente em carga/troca de save ou compra removeria essa consulta repetida. É
prioridade baixa até um Profiler mostrar custo mensurável.

## Itens conhecidos, não contados como descobertas novas

- PNGs de fallback ainda fazem leitura/`LoadImage` fora do scheduler de DXT;
  coordenação com uploads HD já consta em `MobilePerformanceReview2.md`.
- A referência `_floorTwoArtHold` do pré-carregamento de Ghosh/Selfi continua
  sem ciclo de vida explícito. A importância depende de como `AssetMode.Load`
  mantém os objetos após o andar 2; confirmar antes de alegar RAM retida.
- Cache LRU parcial dos três caches GUI e contratos de memória/perfil em
  Android/iPhone continuam condicionais às medições apontadas nas revisões
  anteriores.

## Próximo experimento

Usar os `ProfilerMarker`s existentes (`Azure.Town.CollisionSnapshot` e
`Azure.Town.CollisionQuery`) para medir cidade vazia e cheia, parado e andando,
30/60 FPS, registrando P95/P99 e candidatos testados. Só então implementar a
grade estática (e, se o snapshot aparecer no perfil, a manutenção incremental
dos NPCs). Comparar a mesma rota em Android/iPhone e preservar todas as
verificações de colisão. Nenhum ganho percentual pode ser estimado pela leitura
estática.
