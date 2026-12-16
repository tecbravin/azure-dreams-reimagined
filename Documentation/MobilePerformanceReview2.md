# Performance — revisão após as cinco otimizações (2026-12-14)

Auditoria adicional, sem alterar runtime, arte ou configurações. Não repete como
pendentes o IO local admitido, cancelamento da fila órfã, leases dos moradores,
culling/cache de profundidade ou colisão regional já implementados. Sem Play,
build, saves ou medição em aparelho físico. O Editor está parado e sem erros;
continua1avisoCS0414 anterior em Inventory.cs. Graphify query falhou uvtrampoline;
índice, fontes atuais e GRAPH_REPORT histórico foram usados.

## Prioridades

| Ordem | Oportunidade confirmada | Evidência e proposta | Validação necessária |
|---|---|---|---|
| 1 | **Dar ciclo de vida próprio aos retratos HD.** A melhora dos moradores não cobre estes retratos. | `TowerGameController.StreamedMedia.cs:110..112` chama `StreamedTextures.Get`, que marca legacyPinned (`StreamedTextures.cs:570`). O limite24/128MiB de PNG não se aplica a esse retorno antecipado. Usar donos por diálogo/tela, protegendo speaker atual, próximo retrato e frames de piscada, liberando os anteriores com pequena retenção. | Muitas conversas/expressões na mesma área, trocar speaker/piscada/idioma/estilo e fechar diálogo. Comparar bytes protegidos e recargas; não expulsar um frame ainda desenhado. |
| 2 | **Coordenar PNGs e uploads com o scheduler HD.** Este item secundário da auditoria anterior continua aberto. | `StreamedMedia.cs:122..123/157..161/221..224`: PNGbase é lido/decodificado na chamada; PNG remoto usa LoadImage ao terminar a corrotina. Não participa das reservas/fatias/slot de upload de StreamedTextures. Duas conclusões PNG e um upload HD podem coincidir. Admissão por bytes e uma fila comum de trabalho pesado; dar prioridade à imagem visível. | Diálogos/retratos Classic e PNGs sem blob, conclusões simultâneas, limites de cache; medir frame da cópia/decode/upload. Um LoadImage individual continua indivisível: não prometer decode fatiado só ao enfileirá-lo. |
| 3 | **Reutilizar os objetos do cache de retratos e suas chaves.** | `StreamedMedia.cs:111` monta substring+concatenação para a chaveHD antes de chegar ao cachePNG. No ramo BaseGamePngPaths (`119..120`), até um hit no último retrato remove e recria seu LinkedListNode; o outro ramo já evita mexer no último nó (`130..134`). Guardar chave resolvida e mover nós existentes, sem recriá-los, preservando LRU e preferência pelo HD. | Fixture atual confirma identidade de nó diferente a cada hitbase, igual no hitcomum do último nó. Quantificar GC em Profiler com contador funcional; testar aliases, troca de estilo, frame0/fallback e evicção. |
| 4 | **Cachear geometria touch e deixar o direcional repousar.** Item secundário anterior ainda aberto. | `MobileControlsOverlay.TryVisibleControlsBounds:628..650` faz GetComponentInParent<Canvas> e transforma4cantos por alvo a cada consulta; minimapa usa a consulta inclusive na busca de posição (`MiniMap.cs:251..300`), que pode experimentar até1.404candidatos em layout muito apertado. `MobileControlsOverlay.Update:747..763` atribui transform/cor mesmo oculto/parado. Cachear retângulos por versão de layout/safearea/visibilidade e parar o visual oculto/estabilizado. | Joystick125%, canhoto, resolução/orientação, sliders, diálogo, botões dinâmicos e familiar; hitboxes não podem ficar atrasadas. Em layout estável o minimapa já reutiliza a posição: não tratar a busca completa como custo de todo frame. |
| 5 | **Reduzir revarredura da hierarquia dos atores visíveis.** | O novo culling elimina o trabalho fora da câmera, mas `ActorSpriteDepth.cs:181..188` ainda faz GetComponentsInChildren e até2GetComponentInChildren a cada4..7frames para atores visíveis. Trocar a varredura periódica por invalidação nos locais que criam/trocam componentes/visuais, conservando uma recuperação rara se necessária. | Criar componente em filho existente, trocar banco/material, montar/desmontar moto, armas/escudo, familiar/nova espécie e recarga de script. Medir cenas cheias; não reintroduzir oclusão ou partes esquecidas. |

### Memória dos retratos: dimensão, não pico medido

O manifesto atual tem Weedy_variant0_frame0 em1024x1536 com mips. Na
contabilização do carregador, esse arquivo representa cerca de2MiB emDXT ou8MiB
quando expandido paraRGBA por software. Várias expressões/piscadas já usadas na
mesma geração podem acumular entradas protegidas. Isso não prova que todos os
retratos embutidos foram carregados, nem é medição da RAM total.

`Validation/MobilePerformanceReview2/HdPortraitLifetime.cs` reproduz5checks com
uma textura sintética1px pelo método real StreamImage: retornoHD marca pin
legado, não tem dono explícito e segue protegido mesmo após limpar o cachePNG.
`hd-portrait-lifetime.json` registra a evidência. A proteção é geracional,
**não um vazamento eterno**: geração atual/anterior permanecem protegidas;
transições e pressão de orçamento podem expulsar entradas mais antigas.

## Candidatos condicionais, depois das prioridades

- **Prewarm dos visitantes do andar2** (`FramePacing.cs:164..178`):
  `_floorTwoArtHold` só recebe Add e `_floorTwoArtPrewarmed` não é reiniciado.
  A carga usa AssetMode.Load legado e pode retornar Classic enquanto HD está
  pendente. Definir um dono e um encerramento do prewarm após a transferência
  para as views; rearmar por nova exploração se preciso. Não chamar isto de
  retençãoHD eterna: o carregador pode destruir uma textura antiga mesmo que a
  lista ainda tenha a referênciaUnity. Confirmar exatamente o que foi guardado
  no WebGL antes de quantificar economia ou mudar a antecipação dos visitantes.
- **Expulsão parcial de três cachesGUI** (`InventoryLayout.cs:62/74/100`): ainda
  limpam tudo ao chegar em4.096entradas. CrispFit já temLRU. Registrar frequência
  real de saturação antes de portarLRU; um cache que não atinge o limite não
  justifica a mudança.
- **Clock de moradores suspensos e wrap do log:** já fazem pouco trabalho e
  preservam estado/tempo. Evitar trocar agora por timestamps ou caches maiores
  sem medição; pausas, clips roteirizados e alterações de largura complicam a
  invalidação. O log já cacheia revisão/largura e não refaz wrap em layout estável.

## Limitação descoberta no contador de alocações

`PortraitCacheAllocations.cs` confirma a recriação do LinkedListNode por
identidade de objetos, sem downloads ou decode. Mas
`GC.GetAllocatedBytesForCurrentThread()` retornou0até no controle que cria e
mantém1.000arrays de64bytes. Portanto o contador não é utilizável neste Editor;
os zeros da fixture **não** demonstram ausência de alocações.

Isso também limita a frase “0GC em1.000consultas” da validação anterior: a
estabilidade dos resultados, os testes de lease/oclusão e os skips comprovados
continuam válidos; o total de bytes alocados precisa ser medido novamente com o
Profiler. Corrigida essa interpretação no README da rodada anterior.

O primeiro rascunho da fixture exigia uma diferença positiva no contador e foi
rejeitado pelo próprio teste; o controle revelou a limitação. Depois a fixture
verificou identidade dos nós; erro de compilação do nome ReferenceEquals foi
corrigido para object.ReferenceEquals. Nada disso exigiu alterar runtime.

## Próximo passo

Priorizar1e2para memória e picos de carregamento;3e4são mudanças localizadas;
5exige invalidação bem coberta. Registrar baseline com os marcadores já
adicionados em Android/iPhone30/60FPS, rota fria/quente, P95/P99 e pico de
memória. Não estimar ganho percentual sem medir.
