
## 2026-12-21 — Auditoria de performance dos sistemas recentes
- Quick v7, WebDeferredPlayerBuild.cs FileHash e ScanFiles. Na saída isolada de Quick7, 2438 dos 2445 arquivos de StreamingAssets têm até 4 MiB e somam 410712974 bytes. Cada File.ReadAllBytes cria um array. Validation/Quick8Parallel.cs comparou a mesma lista com quatro tarefas no máximo e buffers por thread de 4 MiB, Hash128.Compute(buffer,0,len) idêntico em todos os caminhos. Tempos em ms 544/509/472 contra 313/246/244. Medianas 509 e 246. Só leitura e hash dos pequenos, cache aquecido, ordem alternada começando pelo atual. GC.GetAllocatedBytesForCurrentThread retornou zero nas duas versões, sem medida confiável de GC. Recomendo limitar buffers ao lote e preservar a verificação de tamanho e leitura integral. Manter hash em blocos dos sete arquivos grandes.
- Scripts-only ainda copia a árvore bruta de 2779 arquivos (687169783 bytes no teste Quick7Inspect) e descarta essa cópia. Verificar se é possível evitar essa etapa na Unity sem tocar em Assets de origem ou enfraquecer verificação pós-build. Não atribuir todo o tempo dos callbacks à cópia.
- TowerGameController.SpellVfx.cs 60,84,160,202,266,279 cria ParticleSystem, gradientes e objetos de impacto e faíscas por evento, com destruição atrasada. CombatOutcomes.cs 177 em diante cria lista, array e sombras temporárias por esquiva. Priorizar pool limitado por efeito, limpar material, paleta, transform e partículas ao devolver, medir combate em área. FramePacing.cs 243–270 já reutiliza os efeitos gerais.
- TowerGameController.GroundItems.cs 335 cria GUIContent e mede título por evento IMGUI. Reutilizar conteúdo e CachedTextHeight como na descrição, invalidando por texto localizado, estilo e largura. SecondTowerMonsters.cs 79 copia as chaves para lista nova por turno com espelho ativo, reutilizar lista e limpar referências após iteração. MonsterTurnSpriteView.cs 593/604 repete busca se faltar locomoção, confirmar ocorrência antes de alterar.
- Revisão estática de runtime, sem perfil de partida ou aparelho. Unity recompile e Console atual sem erros. Nenhum código de produção alterado, sem novo build ou Play.

## 2026-12-21 — Otimizações após Quick v7
WebDeferredPlayerBuild.ScanFiles usa no máximo quatro trabalhadores com ArrayPool, leitura integral validada e hash apenas do trecho preenchido. Mantém a rota de blocos acima de 4 MiB. Validation/Perf8.cs no Editor parado conferiu 2438 hashes contra ReadAllBytes, 344 ms em uma medição da rotina de produção com ordenação e snapshot. Não equivale ao tempo total de build. Inspeção da API pública do Editor não encontrou exclusão do StreamingAssets automático em scripts-only, apenas AddAdditionalPathToStreamingAssets. Mantida a cópia temporária e a proteção v7 para não alterar a origem durante o build.
SpellVfx, CombatOutcomes, FramePacing e TowerGameController reutilizam até 24 sistemas de impacto/faísca por andar separados por configuração e até 12 imagens simultâneas de esquiva com reset de paleta e material. Acima do limite partículas usam criação temporária e sombras adicionais são omitidas. MonsterTurnSpriteView.Palette aceita bloco reutilizável. MonsterTurnSpriteView e ActorLocomotionView vinculam movimento na inicialização e troca de pai. GroundItems usa CachedTextHeight com estilo renovado ao mudar fonte ou tamanho. SecondTowerMonsters reutiliza snapshot de atores.
Perf8.cs PASS na cena de prévia para reuso e isolamento de partículas, reuso de esquiva, expiração de espelho e vinculação tardia. Unity compile e Console atual 0/0, diff-check limpo. Sem partida, nova exportação, medição de FPS ou conferência visual do menu. Próximo teste em aparelho com combate de área, troca de andar e nomes longos no chão.

## 2026-12-21 — Auditoria após Perf8

- Prioridade para o combate. Validation/Perf9.cs em prévia isolada saturou as 24 vagas com o mesmo efeito. Após liberação, outra variante teve 0 acertos em 100 consultas e a antiga ainda funcionava. Em TowerGameController.SpellVfx.cs (60–104), PlayCombatBurst destrói excedentes mesmo com vagas ociosas de outra chave. Substituir a entrada ociosa menos recente quando a chave for nova, sem interromper efeitos ativos nem herdar módulos incompatíveis. Repetir o teste alternando variantes até o segundo uso. A varredura ociosa custou 21,56 ms em 100 mil chamadas no Editor, baixa prioridade.
- Efeitos temporários em SpellVfx, CombatOutcomes e RoostBlume podem deixar referências destruídas em _generated até ClearGenerated. Retirar referências ao expirar e medir a lista após muitos críticos e trocas de andar, mantendo a limpeza ao cancelar.
- WebDeferredPlayerBuild.cs (168–250, 595). QuickPrefix recalcula BundleProducts depois da validação pós-build na rota rápida de scripts. Compartilhar a assinatura pós-build com a gravação do prefixo se não houver gravações intermediárias, mantendo as verificações antes e depois. A cópia de validação WebQuick7 tem 115.867.183 bytes em dois pacotes, referência de escala, sem cronometragem. Reutilizar também o buffer de 4 MiB das leituras grandes de ScanFiles com ArrayPool e devolução em finally, respeitando HashBlockSize.
- Menor prioridade. KohHomeGoodsView e SteamPlume consultam Camera.main por instância. Compartilhar a câmera e invalidar ao trocar a câmera ativa, inclusive na mesma cena.

Unity atualizado e Console atual sem erros ou avisos. Sem mudança no jogo, Play, build novo ou medição em aparelho. Medir P95/P99, alocações e duração do Quick Build antes e depois de implementar.

## 2026-12-21 — Cinco otimizações Perf9 aplicadas

SpellVfx mantém até 24 sistemas, substitui o ocioso menos recentemente usado e registra em _generated apenas a raiz das partículas independentes por andar. CombatOutcomes e RoostBlume reutilizam efeitos de crítico e pólen. TowerGameController limpa a referência na troca de andar. KohHomeGoodsView e SteamPlume usam ActorVisualBudget.Camera por quadro. WebDeferredPlayerBuild reutiliza a assinatura verificada após scripts, recalcula no fallback completo e aluga buffers de 4 MiB com devolução em finally para leitura e cópia.
Unity compilou sem erros ou avisos. Validation/Perf8.cs, Perf9After.cs (100/100 após admitir outra variante, 24 sistemas e uma raiz após 78 substituições) e Perf9Quick.cs (prefixo equivalente, alteração de manifesto e último byte após 4 MiB, modos e ausência de arquivos) passaram no Editor. Console atual limpo. Sem Play, exportação completa ou medição de FPS. Medir tempo real do próximo Quick Build e conferir efeitos e câmera em aparelho.

## 2026-12-21 — Auditoria Perf10

Validation/Perf10.cs, cinco execuções no Editor após aquecimento. Apenas teste e documentação. Nenhuma mudança em produção.

- WebDeferredPlayerBuild.CollectQuickInputs, linhas 431–435. Dos 955 metadados de mídia, 772 já seguem IsPackedImage. Nos 183 restantes, mediana individual 48 ms, em lote 19 ms. Usar ScanFiles para obter o mapa de hashes e reinserir cada hash na posição original da chave. Preservar a ordem evita invalidar recibos existentes.
- ScanFiles, linhas 547–602. Cópia de validação WebQuick7 com 2.445 arquivos, sete acima de 4 MiB. Mediana atual 333 ms contra 309 ms sobrepondo o grupo grande serial ao pequeno paralelo. Uma das cinco rodadas piorou. Prioridade menor. Comparação de hashes individuais idênticos, sem medir custo de juntar as chaves finais. Limitar concorrência e testar com disco frio.
- CornerHud.cs 56 e InputBindings.cs 79. A engrenagem reutiliza GUIContent mas recompõe texto e resolve o atalho por evento IMGUI. Guardar a dica e invalidar ao trocar idioma, dispositivo, controles de toque ou mapeamento. Conferir cidade sem botões virtuais, inventário e torre.
- SteamPlume.cs 90–121. Calcular os sete Random01 só quando mudar o ciclo de cada nuvem, manter idade, oscilação e orientação por quadro. Bounds conservadores podem ser definidos na criação. O segundo componente UV contém idade e deve continuar atualizando.

Unity atualizado e Console atual limpo. Sem Play, novo build, FPS ou perfil de aparelho. Os tempos medem etapas isoladas e não devem ser somados como economia garantida.

## 2026-12-21 — Perf10 aplicado

WebDeferredPlayerBuild agrupa os metadados de mídia avulsa e preserva a posição das assinaturas. Um dos quatro trabalhadores lê os grandes em série enquanto os demais leem os pequenos. CornerHud reutiliza a dica e acompanha idioma, toque, gamepad, ação e caminhos efetivos. SteamPlume guarda sete valores por ciclo e mantém limites fixos, idade e orientação dinâmicas.
Validation/Perf10After.cs conferiu chaves ordenadas e contagens para 2445 arquivos (347/313/322/313 ms) e 183 metadados (16/16/17/16 ms). Perf9Quick passou. Perf10Runtime testou reuso e troca O para P, invalidação simulada de idioma e controle e 45 amostras de UV e limites. Unity compilou e Console atual sem erros ou avisos. Diff-check sem erros. Sem Play, nova exportação ou medição de FPS.

## 2026-12-21 — Auditoria Perf11
- Quick Build, WebDeferredPlayerBuild.ScanFiles (580–598). Em Validation/Perf11Pool.cs o Shared reutilizou a mesma referência 6/6 a 1 MiB e 0/6 a 2 e 4 MiB. Pool limitado Create(4194304,2) deu 6/6 em cada tamanho. Usar o pool limitado existente acima de 1 MiB e devolver ao dono certo, inclusive na troca de tamanho. Medir memória retida com quatro trabalhadores. 54 dos 2445 arquivos nessa faixa, não 54 alocações, pois o trabalhador conserva o buffer. GC.GetAllocatedBytesForCurrentThread devolveu zero mesmo com referências distintas, descartado.
- Arcade.cs 498–501 cria controls sem consumidor, inclusive atalhos e traduções. Remover trabalho morto. Arcade.cs 488 e Bowling.cs 506–519 podem guardar placar e instrução por valores, fase, idioma e atalhos. Racetrack.cs 472–477 idem enquanto a dica aparece. Inspeção estática, sem estimar FPS. ControlsHint geral sem ativação encontrada em Scripts, não priorizar.
- Validation/Perf11.cs no Editor parado, cópia de saída em Validation, aquecimento e três pares por série. Adiar a espera de ScanOutput até depois de CollectQuickInputs preservou as chaves, medianas 914→923 e 938→888 ms. Ganho inconsistente, não priorizar. Sem Play, build completo, saves ou mudança em produção. Unity atualizado e Console atual sem erros ou avisos.

## 2026-12-21 — Perf11 aplicado
WebDeferredPlayerBuild.ScanFiles usa HashBuffers acima de 1 MiB e devolve o buffer ao pool de origem ao crescer ou sair. Arcade elimina controles invisíveis e guarda título e placar por jogo, pontuação, recorde, progresso e idioma. Bowling e Racetrack guardam placares e dicas pelos valores e rótulos efetivamente exibidos, com tempo separado por volta. Nenhuma mudança de paralelismo.
Unity compilou sem erros ou avisos, Console atual 0/0, diff-check dos quatro scripts limpo. Validation/Perf11After.cs passou 19 verificações em prévia isolada, inclusive remapeamento O→P e invalidação simulada de idioma. Validation/Perf10After.cs confirmou assinaturas e contagens de 2445 arquivos (320/280/296/268 ms) e 183 metadados (16/16/15/16 ms). Sem Play, saves ou exportação completa. Medir no próximo Quick Build a duração total e memória retida, e em aparelho o custo por quadro.

## 2026-12-21 — Auditoria Perf12
- WebDeferredPlayerBuild.BuildSettingsKey. Validation/Perf12.cs encontrou 2070 arquivos em Packages (21415797 bytes, 1103 .meta). Em execuções aquecidas, configurações 236/248/236 ms, varredura de pacotes isolada 262/213/215 ms. Perf12Small.cs comparou leituras e hashes ordenados dos 2068 arquivos até 1 MiB, com buffers pré-alocados de 587086 bytes por tarefa. Quatro tarefas 212/215/202/220 ms, oito 136/136/140/145 ms. Assinaturas iguais. Medianas 213,5 e 138 ms. Testar até oito tarefas limitadas pela CPU só para muitos pequenos, preservando ordem, algoritmo de grandes, checagens e orçamento. Medir junto com ScanOutput e em disco lento. Perf12Workers também foi mais rápido, mas usa buffers de 5758464 bytes por tarefa e não reproduz o tratamento de grandes.
- PlayerInputMapping.Display linha 220 e Settings linha 637. Por 10000 chamadas ao rótulo Space, mediana 12,94 ms contra 0,53 ms consultando effectivePath. Mesmo objeto string retornado. Custo CPU pequeno, sem evidência de alocação neste caso. Reutilizar por ação e slot, invalidar em remapeamento, troca de dispositivo/layout, idioma ou configuração de teclado.
- Casino.cs DrawCasino 984–1014 recompõe prêmio, apostas, dicas e resultados por evento IMGUI. Cache limitado por valores exibidos, modo, rolo, fase, idioma e atalho. Preservar cálculo de proximidade. Inspeção estática.
Somente auditoria no Editor parado. Console e compilação atuais sem erros ou avisos. Sem Play, build completo ou medição de FPS.

## 2026-12-21 — Perf12 aplicado
WebDeferredPlayerBuild usa até 8 tarefas limitadas pela CPU apenas para Packages com pelo menos 1024 arquivos e até dois acima de 1 MiB. Demais lotes até 4. PlayerInputMapping.Display guarda quatro rótulos por entrada, por caminho, idioma e revisão de controles, layouts e dispositivos. Casino guarda prêmio e textos por estado, atalho, idioma e proximidade. Consulta o pad uma vez a cada desenho.
Validation/Perf12After.cs e Perf12Only.cs passaram 19 verificações cada (atalhos, gamepad, slots, roleta, prêmio e assinaturas), Perf11After 19 PASS. Medianas em 24 processadores lógicos, 2070 arquivos, 4 amostras por modo. Pacotes isolados 225,5→139,5 ms. Com verificação simultânea da saída, pacotes 308,5→196 ms, conjunto 379→384,5 ms, sem ganho conjunto demonstrado. Compilação e Console atual sem erros ou avisos, diff-check dos scripts sem erros. Sem Play, saves ou exportação completa. Medir duração total no próximo build.

## 2026-12-21 — Auditoria pós-publicação no Unity Play

O Quick6 em Validation/WebQuick6-db84cf4b911c46eaa25c5af50da71a30 levou 191,49 s. O BuildReport registra 126,40 s no player incremental (dentro do pós-processamento), 22,01 s de compactação e 15 s nas cenas. Os 2.463 arquivos locais somam 749,8 MB sem duplicatas exatas por SHA-256. Arte HD ocupa 297,1 MB, Build 191,8 MB, mídia 130,3 MB e WebPacks 115,9 MB. Tempo de envio não medido.

Prioridade 1. WebDeferredPlayerBuild.QuickPrefixWithProducts inclui ProjectVersion.txt da raiz, criado às 14h42 após o recibo das 14h27. Seus 85 bytes são idênticos a ProjectSettings/ProjectVersion.txt. No Editor, FilesKey retornou 459814c9dfea2f8d7bcb6ec81b8944c4 e, omitindo apenas essa cópia em memória, 507fffb1f47ab2adbe589a545303681e, igual ao recibo quick-v7-1693649e20261da61f14667ff68b6d29. Com os demais campos do recibo fixos, QuickAction deu Full para scripts iguais e alterados. Sem a cópia deu Reuse e ScriptsOnly respectivamente. Normalizar apenas essa cópia na raiz se idêntica ao arquivo do projeto, tanto ao gravar quanto ao verificar. Testar também versão divergente e alteração real no player, que devem invalidar o cache.

Prioridade 2. Manter uma pasta fixa por perfil nas publicações recorrentes. QuickReceipt depende do caminho absoluto e Quick6Export usa um GUID por execução. O menu Quick já usa destino estável. Conferir se a janela Publish na etapa inicial aponta para o último destino validado e avisar em caso de divergência, pois já reteve Master_WebGL. Preservar a confirmação manual.

Auditoria apenas. Nenhum novo build, upload ou alteração de código ou do pacote. Medir no mesmo destino após publicar, com projeto idêntico e depois com alteração só de C#. Os tempos acima são referência, sem estimativa de economia garantida.

## 2026-12-21 — Publicação incremental no Unity Play

WebDeferredPlayerBuild.cs exclui da assinatura apenas a cópia de ProjectVersion.txt na raiz idêntica byte a byte ao projeto. Quick6Export.cs local usa o comando PlayQuickBuild do menu com pasta fixa, configurações restauradas e suporte ao reuso. Quick e Release selecionam o destino validado e sincronizam Publish se aberto em Start. Integração por reflexão na janela interna da Unity, com aviso se não puder sincronizar. Envio continua manual.

Validation/Publish21/Cache.cs confirmou Reuse, ScriptsOnly e Full para versão divergente ou alteração de index.html. Assinatura dos produtos do Quick6 publicado igual ao recibo. Window.cs confirmou Start sincronizado sem avançar e SelectGame preservado em instância isolada. Unity compilou e Console sem erros ou avisos. Sem novo build ou upload. Primeira execução no destino fixo pode precisar de build completo.

## 2026-12-21 — Revisão adicional do Unity Play

1. WebDeferredPlayerBuild.cs linhas 98–104, 705–733 e 755–787. Release chama BuildDeferred com settings nulo. PrepareBundles ignora reuso, apaga bundles-v2.txt compartilhado e chama BuildBundles sem regravar o recibo. Habilitar assinatura própria do Release com dependências e produtos verificados. Manter geração completa do player. Medir Release repetido e Quick → Release → Quick.
2. Linhas 215–229 e 434–456. Quick depende dos produtos intermediários compartilhados mesmo para reusar uma saída pronta. A ausência desses produtos força Full. Separar validação da saída final e dependências de origem da exigência dos intermediários para recompilar. A perda só de bundles-v2.txt não força Full nessa etapa.
3. Linhas 411–425. HasPlayBundle aceitou a saída publicada e rejeitou a pasta sem loader, mas aceitou grupo antigo com URLs ausentes no HTML, arquivos vazios e conteúdo inválido. Teste isolado em Validation/Publish21/test-22a08fd74b9f43fc94a5db7e0320e00a. Validar URLs do template, tamanhos e cabeçalhos antes de selecionar o destino. Não demonstra erro na publicação real.
4. Quick6 local, uma amostra de ScanOutput em 2.445 arquivos levou 703 ms e QuickPrefixWithProducts 35 ms com chave de bundles fornecida. A varredura já ocorre em paralelo com BuildSettingsKey. Prioridade menor. Registrar causa do Full e tempo por fase para comparar próximas execuções.

Somente auditoria. Editor sem erros ou avisos atuais. Sem build novo, upload ou alteração no pipeline.

## 2026-12-21 — Cache separado e validação de publicação implementados

WebDeferredPlayerBuild.cs mantém o player completo do Release com cache próprio de bundles verificado por configurações, dependências e quatro produtos. Quick v8 reutiliza o resultado verificado sem intermediários, mas exige o manifesto e produtos idênticos para recompilar só scripts. A primeira execução exige novo recibo. Console registra motivo, tempos por fase e total dos comandos de menu. WebStreamedTextureDeduplication.WebNode compartilha o Node da Unity com Tools/validate_unity_play.cjs. Antes de aceitar um player novo o script confere URLs do template Default, loader, descompressão e assinaturas de conteúdo. Reuso confere hashes.

Validation/Publish21/ValidatePlayer.cjs 8 casos passaram, Quick6 publicado aceito, CacheV8.cs confirmou reuso, invalidação por alteração de saída, configuração e produtos, inclusive produto vazio. Unity recompilou sem erros ou avisos, Console atual limpo. Sem novo build completo ou upload. Medir o tempo real no segundo Release e em Quick → Release → Quick. Brotli testado com dados sintéticos.

## 2026-12-21 — Auditoria posterior ao cache v8

- Quick valida o player e só depois calcula a assinatura de StreamingAssets no build completo e no de scripts. Sobrepor as duas leituras independentes, aguardando ambas antes de aceitar ou assinar. Manter chamadas do Editor na thread principal. Medir contenção em disco.
- Em CollectQuickInputs, qualquer Tools/*.cjs invalida o player. Separar a versão do validador da assinatura dos geradores. Ao mudar apenas a validação, verificar novamente a saída intacta e atualizar o recibo depois do sucesso. Manter os scripts de transformação e suas dependências na chave.
- Teste sintético aceitou dois grupos completos em Build com apenas um referenciado no HTML. Detectar e avisar antes do envio, sem excluir arquivos automaticamente. O grupo real ocupa 191.839.521 bytes. Não há grupo duplicado na amostra publicada.
- Scripts-only já evita repack. BuildQuickScripts prevê mover e descartar a cópia bruta da Unity. Fontes StreamingAssets locais sem .meta totalizam 2.779 arquivos, 687.169.783 bytes. Medir bytes reais da pasta raw e duração da limpeza antes de mudar o fluxo.
- Node 22.16 da Unity, Quick6 Gzip, ordem ABBAAB em duas rodadas. Tempo atual em ms 1016/3815/987 e 1022/1007/1787, buffers de 256 KiB 4129/1543/846 e 707/690/1468. Na segunda rodada CPU mediana caiu de 1484 para 952 ms, sem ganho estável de tempo total no conjunto. Baixa prioridade.

Somente auditoria e testes isolados, Console atual limpo, sem build ou envio.

## 2026-12-21 — Quick v9 e validação paralela

WebDeferredPlayerBuild.cs assina StreamingAssets em paralelo com a validação do player novo no Quick completo e scripts-only. Aguarda a tarefa mesmo em falha. O recibo v9 inclui o hash de validate_unity_play.cjs separado das ferramentas geradoras. Mudança apenas no validador exige nova validação antes de atualizar o recibo e reutilizar o player. Primeira execução Quick exige recibo novo. O validador usa buffers de 256 KiB para leitura e Gzip e emite aviso com nomes e bytes dos arquivos extras de player na pasta Build, sem excluir arquivos. Scripts-only registra quantidade, bytes, tempo de inventário e limpeza da cópia bruta quando produzida.

Unity recompilou e Console atual sem erros ou avisos. Validation/Publish21/ValidatePlayer9.cjs passou 10 casos, inclusive aviso de 4 arquivos antigos preservados. CacheV9.cs no Editor confirmou que as assinaturas paralelas com e sem dicionário correspondem à sequencial nos 2.445 arquivos da cópia Quick6 (557.938.711 bytes de StreamingAssets já processados). Sem novo build ou publicação. Volume temporário real e economia total só poderão ser medidos na próxima compilação de scripts. Nenhuma mudança no mecanismo de cópia da Unity.

## 2026-12-21 — Auditoria posterior ao Quick v9

- WebDeferredPlayerBuild.QuickPlayer aguarda o scan da saída imediatamente após BuildSettingsKey. Adiar o join até depois de CollectQuickInputs, com finally antes de qualquer gravação. Somente a leitura dos arquivos da saída roda fora do thread do Editor. Testar contenção de disco.
- Medições isoladas no Editor, sem Refresh ou troca de perfil, em ms. BuildSettingsKey 876/181/187, CollectQuickInputs 956/618/620 para 9958 arquivos, 593 scripts 102/99/85 e 183 mídias 113/51/55. Ganho potencial depende do tempo restante do scan, sem estimativa de tempo total.
- A chave inclui ProjectSettings/ProjectSettings.asset.before-diag e sete Markdown em Assets fora de Resources e StreamingAssets. Excluir apenas backups identificados e documentação sem dependência do player ou dos geradores. Manter arquivos usados pelo processo e assinaturas de dependências.
- MediaMatches em QuickPlayer retorna o relatório de sucesso sem recibo se alguma mídia divergir. Informar qual arquivo divergiu e impedir seleção automática se mídia obrigatória estiver faltando ou for inválida. Teste byte a byte nas 183 mídias avulsas da cópia publicada Quick6 encontrou zero divergências.
- Nenhum recibo v9 encontrado. Sem nova build, publicação ou alteração no pipeline. Console atual sem erros ou avisos.

## 2026-12-21 — Quick v9, entradas e validação das mídias
WebDeferredPlayerBuild.cs aguarda o scan da saída após coletar as entradas no thread principal. Exclui da assinatura apenas sete notas por caminho e ProjectSettings.asset.before-diag. VerifyMedia agora lança InvalidDataException com o caminho antes do recibo e da seleção automática de uma saída inválida. Atualização incremental com divergência tenta Full.
Unity recompilou e Console atual sem erros ou avisos. Validation/Publish21/Inputs.cs passou na cópia Quick6 com 183 mídias, três falhas simuladas em memória e sete notas fora das dependências de 3748 raízes. Configurações 965 ms e coleta 580 ms em uma execução isolada. Sem build completa, Play ou envio. A mudança de chave pode exigir uma primeira build completa. Medir o tempo total em duas execuções seguintes do Quick.

## 2026-12-21 — Auditoria das leituras do Quick v9
Cinco rodadas isoladas no Editor sobre a cópia de validação Quick6. Medianas em ms. Mesmas assinaturas em todas as comparações. Ensaios em Validation/Publish21/ReadGroups.cs e MetaGroups.cs.
- CollectQuickInputs, 2594 metadados de imagens e HD. ScanOrderedFiles com limite 4 levou 279 ms e com limite 8 levou 174 ms. Preferir o limite 8 apenas para lotes grandes de arquivos pequenos. O ensaio de dependências de 9365 caminhos levou 33 ms. Sobrepor essa fase ao lote de 8 levou 178 ms em conjunto. Evitar cache persistente de dependências.
- QuickPlayer, assinaturas dos scripts, mídias e player em série 164 ms, concorrentes 100 ms. Só iniciar a leitura do player com recibo elegível e entradas compatíveis. Aguardar todas as tarefas inclusive em exceção e conferir contenção com disco frio.
- TryRefreshMedia ainda lê a saída toda após trocar uma mídia e depois relê fontes. A cópia tem 557938711 bytes em 2445 arquivos e as mídias de entrada somam 133 MiB. Avaliar leituras concorrentes mantendo verificação integral, sem presumir integridade por data ou tamanho. Ganho não medido.
Sem alteração no pipeline, build ou envio. Medir tempo completo antes de projetar ganho conjunto.

## 2026-12-21 — Leituras paralelas do Quick implementadas
WebDeferredPlayerBuild.cs permite até oito leitores em grandes lotes de metadados pequenos. ReadSignatures aguarda todos os grupos mesmo em falha. Scripts e mídias são lidos junto do player quando elegível. Após troca de mídia avulsa, confere fontes e saída em paralelo antes do recibo. Formato v9 mantido.
Validation/Publish21/ParallelReads.cs no Unity, cinco pares com assinaturas idênticas, medianas em ms para 2594 metadados 284→181, 593 scripts + 183 mídias + player 173→142, saída + fontes 425→377. Teste de falha aguardou o leitor restante. RefreshParallel.cs substituiu mídia em pasta isolada e recusou chave divergente sem deixar recibo. Compile e Console atual sem erros ou avisos. Sem build completa ou publicação.

## 2026-12-21 — Auditoria da preparação HD
Validation/Publish21/PreflightBench.cjs distribuiu os candidatos reais de repack_webgl_hd_textures.cjs entre quatro grupos. 741 entradas elegíveis e 722 acertos por execução com cache aquecido. Medianas de cinco pares 503→232 ms. Com cache isolado vazio 7450→3865 ms, uma execução por modo, sem limpar cache do sistema operacional. Priorizar quatro leitores com fila limitada, aguardar todos em falha e preservar diagnóstico por arquivo. A checagem pode coincidir com a dos bundles.
A versão do cache de compressão inclui main.toString(). Separar a lógica de orquestração das funções que geram bytes para evitar invalidar texturas com ajustes de agendamento. Manter os parâmetros e funções relevantes na assinatura e testar invalidação. Ganho não medido.
Validation/Publish21/ImageBench.cjs, cinco pares após aquecimento, manter canônicos de dedupe_webgl_media.cjs em memória economizou 19 ms (269→250 ms) por cerca de 4 MiB de buffers acumulados. Contagens iguais de aliases 55 e 92. Baixa prioridade. Sem alteração de produção, build ou publicação.

## 2026-12-21 — Otimizações HD implementadas
Tools/repack_webgl_hd_textures.cjs usa quatro leitores compartilhando a fila, para de distribuir trabalho em falha e espera os leitores. check-v3 e pack-v3 separam validação e compressão do agendamento. Primeira execução renova os caches. Tools/dedupe_webgl_media.cjs mantém até 8 MiB de PNGs por grupo, com releitura acima do limite e comparação byte a byte.
Pré-validação real de 722 atlas em 3838 ms e 419 ms com 722 acertos. Validation/Publish21/HDRegression.cjs com os backups repack e media de id 9cdd70f7-2535-47be-981c-88bc196c01c6 em ~/edits/orig, amostra de 16 entradas e decodificadores simulados. 643 saídas idênticas, 26 acertos incluindo 12 deltas após mudar concorrência, zero após alterar qualidade Brotli, atlas inválido rejeitado pelo nome. Node syntax e diff-check passaram. Unity atualizado e Console sem erros ou avisos. Sem build WebGL completa ou upload.
