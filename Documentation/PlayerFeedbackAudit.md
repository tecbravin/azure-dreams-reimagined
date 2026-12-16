# Auditoria de feedback das ações do jogador — 11/12/2026

## Atualização de implementação — 2026-12-11

Diagnóstico abaixo é o snapshot anterior às correções. Foram aplicados os pedidos selecionados pelo dono: gesto/som de lift sem alvo (1turno na torre), som de ordens inválidas, hover/pressão compartilhados incluindo IA desktop, cue616 original recuperado, mensagem Sand, Download→Baixando, Cancel no timeout, roleta0aposta e setas do manual desabilitadas nos extremos. Evidências: Validation/FluencyPolish/README.md. Restrição de lift de Koh sapo permanece; demais contextos silenciosos não solicitados (wait vazio, interação vazia, parede, sort sem mudança etc.) continuam como oportunidades e não foram declarados resolvidos.


Auditoria de diagnóstico, sem correções no runtime. Foram varridos **395 scripts C# de runtime**, com **170 pontos de definição/chamada de controles em43 arquivos**, e rastreados os caminhos compartilhados de entrada, UI e gameplay abaixo. Não são170 ações distintas: wrappers e chamadas repetidas aparecem no inventário técnico. Relatório por família de ação, incluindo recusas e limites.

**Critério:** pelo menos um retorno perceptível após aceitar uma ação (mudança visual clara, pose, efeito, texto ou som). Hover/pressão ajudam a reconhecer o controle, mas não provam que o comando funcionou. Não foi exigido som em cada frame de caminhada/pinça/arraste. Mute escolhido pelo usuário, animações bloqueadas por cutscene/turno ocupado, auto-picking desligado e controles intencionalmente escondidos não são falhas de feedback. Repetir uma orientação já escolhida não foi tratado como bug independente.

**Validação:** revisão de chamadas/guards, prévia GPU com o método real DrawInventoryButton, resolução de cues via AssetMode e metadados de AudioClip no Editor parado. Não controlei a partida, não executei Play e não gravei saves/PlayerPrefs. Não ouvi todos os efeitos nem percorri cada evento em aparelho/browser; a existência no código/asset não prova intensidade perceptível em jogo. Este é um inventário de lacunas confirmadas no código, não uma certificação audiovisual integral de toda partida.

## Ações que podem terminar sem confirmação perceptível

A coluna descreve o caso exato; a mesma ação pode ter bom feedback em outro contexto. No mobile, pressão do ícone pode existir mesmo quando a ação do mundo é recusada.

| ID | Prioridade | Ação/caso | Lacuna confirmada | Evidência |
|---|---|---|---|---|
| F01 | Alta | Levantar na cidade sem item/vaso ao alcance | Teclado/controle: retorna sem som, mensagem ou tentativa animada. O ícone mobile ainda afunda, mas não informa que não encontrou alvo. As duas buscas falham e Update termina o ramo. | [TowerGameController.cs:710](../Assets/AzureDreams/Scripts/TowerGameController.cs#L710) |
| F02 | Alta | Levantar na torre sem objeto/monstro elegível | TryTowerLift retorna false se não há objeto à frente/nos pés; também há recusas silenciosas para NPC, submerso e Koh sapo. Monstro pesado e resistência aleatória já têm mensagem e não entram nesta lacuna. | [TowerGameController.Lift.cs:78](../Assets/AzureDreams/Scripts/TowerGameController.Lift.cs#L78) |
| F03 | Alta | Confirmar ordem inválida para familiar | Assist sem mistura, direção fora do mapa, habilidade de espécie sem alvo/linha válida e Move bloqueado retornam antes de Confirm. O seletor continua igual. Mais visível por teclado/controle: o seletor por toque omite casas inválidas. | [TowerGameController.InventoryMenu.cs:277](../Assets/AzureDreams/Scripts/TowerGameController.InventoryMenu.cs#L277) |
| F04 | Média | Passar turno sem nenhum acontecimento perceptível | Quando Koh fica parado, familiares/monstros não se apresentam e não há efeitos/MP ou status visivelmente mudando, o turno lógico acaba sem cue próprio de espera. Mobile tem pressão do botão, mas teclado/controle não confirmam o turno. Não adicionar pausa extra seria importante numa correção futura. | [TowerGameController.SequentialTurns.cs:84](../Assets/AzureDreams/Scripts/TowerGameController.SequentialTurns.cs#L84) |
| F05 | Média | Interagir sem alvo | Na cidade, depois de todas as buscas de objeto/NPC/porta/balcão falharem, Interact termina silenciosamente. Na torre, sem evento/item/elevador/armadilha e sem erva no fallback, também não há resposta. Virar segurando Confirm+direção é outra ação, que já muda a pose. | [TowerGameController.cs:817](../Assets/AzureDreams/Scripts/TowerGameController.cs#L817) |
| F06 | Média | Tentar andar contra parede/limite/altura bloqueada na torre | MoveInTower pode apenas virar Koh. Se já está na mesma direção, CanTowerStep falha e não há movimento, bump, som ou mensagem da recusa. Não se trata do motor de passo normal. | [TowerGameController.Movement.cs:369](../Assets/AzureDreams/Scripts/TowerGameController.Movement.cs#L369) |
| F07 | Média | Aposta que não pode mudar / iniciar roleta com aposta zero | Slots: aumentar além de 3 moedas/sem100G ou diminuir abaixo de1. Roleta: aumentar além de10000/sem100G, diminuir abaixo de0, confirmar aposta0. As condições impedem a mudança e não há else com resposta. Mudanças válidas já têm Cursor e contador. | [TowerGameController.Casino.cs:506](../Assets/AzureDreams/Scripts/TowerGameController.Casino.cs#L506) |
| F08 | Média | Ordenar inventário já ordenado | SortInventory não tem som/mensagem. Se ordem, página e seleção já são as mesmas (página1, primeira linha), não há mudança visível. A ordenação inicial que realmente muda as linhas tem feedback visual. | [TowerGameController.ItemCommands.cs:39](../Assets/AzureDreams/Scripts/TowerGameController.ItemCommands.cs#L39) |
| F09 | Baixa | Chamar/montar/desmontar moto em contexto impossível | Atalho sem compra ou dentro de interior: as tentativas falham sem explicação. Pilotando e no ar: desmontar retorna true sem desmontar nem dar motivo. IMPORTANTE: moto longe não é falha no atalho, pois há fallback SummonAuraBike que a reposiciona visivelmente; não foi contado como lacuna. Mobile esconde o botão antes da compra. | [TowerGameController.AuraBike.cs:163](../Assets/AzureDreams/Scripts/TowerGameController.AuraBike.cs#L163) |
| F10 | Baixa | Insistir no zoom no mínimo/máximo | ReadCameraZoom limita a faixa .55..1.8. No limite, tecla/controle/pinça não mudam imagem nem mostram indicação de limite; não há cue extra. Zoom dentro da faixa já responde pelo movimento da câmera. | [TowerGameController.Camera.cs:38](../Assets/AzureDreams/Scripts/TowerGameController.Camera.cs#L38) |
| F11 | Baixa | Anterior/próxima no limite do manual | ChangeManualPage retorna se já está na página1/32; as setas usam confirmSound:false e não são desabilitadas visualmente no limite. A navegação válida toca Cursor e troca a imagem. | [TowerGameController.Title.cs:390](../Assets/AzureDreams/Scripts/TowerGameController.Title.cs#L390) |

## Feedback parcial, ambíguo ou sem destaque de interação

Estes casos NÃO foram classificados como completamente sem feedback.

| ID | Prioridade | Ação/caso | O que falta / o que já existe | Evidência |
|---|---|---|---|---|
| P01 | Alta | Hover/pressão dos botões customizados e linhas | DrawInventoryButton pinta o fundo com base apenas em selected e usa GUIStyle.none. Não há destaque próprio do retângulo por hover/pressão. Pode haver escurecimento herdado do TEXTO; por isso não é ausência total de hover. Abrange HudFormButton/Choice (configurações, gráficos, mapeamento e menus/lojas que os usam), abas/ações do inventário, escolhas de diálogo, manual/galeria, confirmação do nome do Kewne e livro da Weedy. Linhas de item/familiar e cartões de save também usam hits invisíveis; estado selecionado existe, hover/foco do mouse não se acompanha. Botões com GUI.skin.button e engrenagem/mobile SettingsGearVisual não entram. | [TowerGameController.Inventory.cs:567](../Assets/AzureDreams/Scripts/TowerGameController.Inventory.cs#L567) |
| P02 | Média | Ícones rápidos de IA no desktop | DrawPartyQuickAiButton desenha o ícone e GUI.Button(...GUIStyle.none), sem hover/pressão próprios. A alteração de modo/ícone/mensagem após aceitar existe. Mobile já tem SettingsGearVisual e giro da moeda. | [TowerGameController.PartyVitalsHud.cs:58](../Assets/AzureDreams/Scripts/TowerGameController.PartyVitalsHud.cs#L58) |
| P03 | Alta | Aumento de atributo com erva/Pita/Big Pita | ApplyInventoryEffect chama AttributeIncrease=616, mas AssetMode.Load<AudioClip>(Sfx/Retail/616) é NULL em Classic e Redesigned. Falta a trilha sonora específica prometida pelo código; mensagem e flash verde (HD) permanecem. O som genérico de usar/comer pode existir, portanto não é efeito totalmente silencioso. | [TowerGameController.ItemEffects.cs:166](../Assets/AzureDreams/Scripts/TowerGameController.ItemEffects.cs#L166) |
| P04 | Média | Usar Sand/lixa sem equipamento elegível | ExecuteItemCommand já tocou Confirm, mas SandUpgradeTarget==null retorna sem dizer por que o item não teve efeito. Som de clique confirma o botão, não a execução da melhoria. | [TowerGameController.ItemCommands.cs:411](../Assets/AzureDreams/Scripts/TowerGameController.ItemCommands.cs#L411) |
| P05 | Baixa | Mapeamento expira ou é cancelado durante captura | A captura termina com _rebindingRow=-1 no timeout de10s/Esc, sem aviso específico de expirado/cancelado. O rótulo de captura volta ao vínculo antigo, que é feedback visual existente. Associação válida tem Confirm; conflitos já mostram _mappingNotice. | [TowerGameController.InputBindings.cs:106](../Assets/AzureDreams/Scripts/TowerGameController.InputBindings.cs#L106) |
| P06 | Média | Início e espera do download de imagem na galeria | O botão é desabilitado/atenuado via GalleryButtonState enquanto _galleryDownloading; só ao final aparece sucesso/erro. Falta estado textual baixando/progresso, principalmente durante espera até20s da textura ou requisição até30s. Não foi classificado como totalmente sem retorno porque o estado disabled muda. | [TowerGameController.Gallery.cs:85](../Assets/AzureDreams/Scripts/TowerGameController.Gallery.cs#L85) |

## Cobertura dos caminhos de ação

“Já tem retorno” nesta matriz significa que o caminho de código o prevê; não substitui uma sessão audiovisual no dispositivo.

| Família auditada | Retorno encontrado / exceção | Fonte de entrada ou execução |
|---|---|---|
| Mover/correr cidade e torre | Deslocamento/poses/ciclo de passos; casos bloqueados F06 | [TowerGameController.cs:792](../Assets/AzureDreams/Scripts/TowerGameController.cs#L792) |
| Virar sem andar, direcional analógico, swipe horizontal | Orientação/pose; joystick inclina conforme direção. Sem necessidade de som em cada frame | [TowerGameController.MobileGestures.cs:13](../Assets/AzureDreams/Scripts/TowerGameController.MobileGestures.cs#L13) |
| Pular na cidade e corrida | Pose/altura e Jump; ação já tem resposta | [TowerGameController.Movement.cs:68](../Assets/AzureDreams/Scripts/TowerGameController.Movement.cs#L68) |
| Câmera por teclado/controle/gesto | Imagem gira/aproxima; limite F10 | [TowerGameController.Camera.cs:38](../Assets/AzureDreams/Scripts/TowerGameController.Camera.cs#L38) |
| Interagir, portas, conversa, entrar/sair de prédio | Abertura/transição/janela/fala; sem alvo F05 | [TowerGameController.cs:817](../Assets/AzureDreams/Scripts/TowerGameController.cs#L817) |
| Moto chamar/montar/pilotar/desmontar | Moto reposicionada, pose e som ao conduzir; contexto F09 | [TowerGameController.AuraBike.cs:143](../Assets/AzureDreams/Scripts/TowerGameController.AuraBike.cs#L143) |
| Ataque vazio/acerto/erro/crítico e varinhas | Pose/swing; dano/miss/log/flash; não confundir falta de alvo com ausência de animação | [TowerGameController.Actions.cs:67](../Assets/AzureDreams/Scripts/TowerGameController.Actions.cs#L67) |
| Esperar/passar turno | Ações do mundo mostram resultado; turno vazio F04 | [TowerGameController.SequentialTurns.cs:84](../Assets/AzureDreams/Scripts/TowerGameController.SequentialTurns.cs#L84) |
| Coletar automático/manual, moeda, inventário cheio | Pickup/CoinPickup, item deslocado e log; lotação tem texto | [TowerGameController.GroundItems.cs:193](../Assets/AzureDreams/Scripts/TowerGameController.GroundItems.cs#L193) |
| Levantar, colocar, arremessar item/monstro/vaso | Sons/poses/trajetória e mensagens; alvo ausente F01/F02 | [TowerGameController.Lift.cs:32](../Assets/AzureDreams/Scripts/TowerGameController.Lift.cs#L32) |
| Inventário abrir/fechar/paginar/selecionar/ações | Menu, seleção, Confirm/Cancel/Cursor; hover P01 e ordenar F08 | [TowerGameController.ItemCommands.cs:125](../Assets/AzureDreams/Scripts/TowerGameController.ItemCommands.cs#L125) |
| Equipar/desequipar, usar/dar/drop/hold/warm | Mudança de estado, efeito/log/pose e cues; Sand P04, bonus P03 | [TowerGameController.ItemCommands.cs:261](../Assets/AzureDreams/Scripts/TowerGameController.ItemCommands.cs#L261) |
| Usar/criar/cancelar efeito de item, cura, status e atributo | ApplyInventoryEffect e apresentação; cues de atributo ausentes P03 | [TowerGameController.ItemEffects.cs:152](../Assets/AzureDreams/Scripts/TowerGameController.ItemEffects.cs#L152) |
| Invocar/devolver/renomear familiar, substituir colar | Pose/som/menu/nome/log; erros de distância/espaço têm texto | [TowerGameController.FamiliarInventory.cs:13](../Assets/AzureDreams/Scripts/TowerGameController.FamiliarInventory.cs#L13) |
| Familiar: IA1–6, formação, comando manual, fusão | Modo/ícone/seleção/efeito/log; ordem inválida F03 e ícone desktop P02 | [TowerGameController.InventoryMenu.cs:277](../Assets/AzureDreams/Scripts/TowerGameController.InventoryMenu.cs#L277) |
| Minimapa abrir/fechar/ampliar | Painel muda/tween; cegueira impede abertura sem cue adicional (ver limites abaixo) | [TowerGameController.MiniMap.cs:81](../Assets/AzureDreams/Scripts/TowerGameController.MiniMap.cs#L81) |
| Comprar/vender/temperar, general/monster shop, infusão | Texto/mercadoria/saldo, menus e cues; falhas dinheiro/espaço descritas | [TowerGameController.BarryShop.cs:12](../Assets/AzureDreams/Scripts/TowerGameController.BarryShop.cs#L12) |
| Construir, doações, barracas, presentes/serviços NPC | Pergunta/confirmação/diálogo/saldo/obra; herdam hover P01 | [TowerGameController.Construction.cs:13](../Assets/AzureDreams/Scripts/TowerGameController.Construction.cs#L13) |
| Depósito, sacar/depositar/dar familiar | Linhas/quantidade mudam; _storageFeedback nos erros | [TowerGameController.HomeStorage.cs:11](../Assets/AzureDreams/Scripts/TowerGameController.HomeStorage.cs#L11) |
| Salvar, substituir, carregar | Pergunta, resumo/slot, mensagem de sucesso e Restore; carregar muda cena | [TowerGameController.Checkpoints.cs:119](../Assets/AzureDreams/Scripts/TowerGameController.Checkpoints.cs#L119) |
| Título Novo/Continuar/Menu/Sair, estilo inicial | Seleção/cristais/animação/som/troca de tela ou fechamento do programa | [TowerGameController.Title.cs:269](../Assets/AzureDreams/Scripts/TowerGameController.Title.cs#L269) |
| Manual, galeria, livro da Weedy | Página/imagem/seleção; P01/F11/P06 em casos específicos | [TowerGameController.Gallery.cs:21](../Assets/AzureDreams/Scripts/TowerGameController.Gallery.cs#L21) |
| Diálogos e escolhas, confirmar nomes | Texto/portrait muda; Confirm/Cursor/Cancel nos wrappers; hover P01 | [TowerGameController.TownStories.cs:436](../Assets/AzureDreams/Scripts/TowerGameController.TownStories.cs#L436) |
| Vídeos, subir título e créditos: skip/duplo toque | Vídeo encerra/prossegue ou menu aparece; não precisa de som adicional para reconhecer sucesso | [TowerGameController.VideoInput.cs:15](../Assets/AzureDreams/Scripts/TowerGameController.VideoInput.cs#L15) |
| Configurações áudio/idioma/estilo/auto-picking/botões | Estado/valor/idioma/painel muda, sons nas escolhas; slider já tem knob/valor | [TowerGameController.Settings.cs:380](../Assets/AzureDreams/Scripts/TowerGameController.Settings.cs#L380) |
| Gráficos/resolução/partículas | Checkbox/slider/preset/imagem mudam; intensidade é feedback visual suficiente | [TowerGameController.Graphics.cs:22](../Assets/AzureDreams/Scripts/TowerGameController.Graphics.cs#L22) |
| Botões virtuais tamanho/opacidade/canhoto/FPS | Valor e layout alterados; FPS mostra escolha30/60, não promete aparelho capaz de atingir60 | [TowerGameController.MobilePreferences.cs:9](../Assets/AzureDreams/Scripts/TowerGameController.MobilePreferences.cs#L9) |
| Mapear dois atalhos por ação e dispositivo | Captura/valor/aviso de conflito e som sucesso; timeout P05 | [TowerGameController.InputBindings.cs:130](../Assets/AzureDreams/Scripts/TowerGameController.InputBindings.cs#L130) |
| Arrastar listas/scroll/sliders | Lista/scrollbar/knob/valor acompanha dedo; sem clique acidental ao soltar | [TowerGameController.MobileListDrag.cs:56](../Assets/AzureDreams/Scripts/TowerGameController.MobileListDrag.cs#L56) |
| Botões mobile/joystick/moedas IA | Tint/pressão/escala/inclinação/flip; vibração onde suportada não é único retorno | [SettingsGearVisual.cs:62](../Assets/AzureDreams/Scripts/SettingsGearVisual.cs#L62) |
| Slots e roleta | Som de aposta válida, início/parada/pulo/moedas/resultados; recusas F07 | [TowerGameController.Casino.cs:491](../Assets/AzureDreams/Scripts/TowerGameController.Casino.cs#L491) |
| Arcade toupeiras e rebatidas | Pose/cues acerto/erro e placar/resultados | [TowerGameController.Arcade.cs:10](../Assets/AzureDreams/Scripts/TowerGameController.Arcade.cs#L10) |
| Boliche | Fase/posição/bola/pinos/placar e cues | [TowerGameController.Bowling.cs:8](../Assets/AzureDreams/Scripts/TowerGameController.Bowling.cs#L8) |
| Ginásio e corrida Nyuel | Catch/Miss/Record e placar; movimento/pulo/câmera/resultados da corrida | [TowerGameController.Racetrack.cs:9](../Assets/AzureDreams/Scripts/TowerGameController.Racetrack.cs#L9) |

## Limites adicionais da interface e acessibilidade

- Minimap sob cegueira: UpdateMinimap chama CloseMinimap antes de processar Map. O status de cegueira existe, mas a tentativa de abrir o mapa não recebe razão específica.
- Sliders, rolagem, lista de saves/inventário e seleções com Clamp não emitem um sinal próprio ao insistir no fim/início. O cursor/knob/posição já comunica o limite; fica como lacuna de confirmação de limite, prioridade baixa, não como falha de mudança válida.
- Parte dos retornos depende somente de som ou de diferença pequena de cor/texto. A auditoria não mediu contraste, volume relativo à música nem acessibilidade de todos os shaders/cores. Não se deve concluir que “tem PlayRetailSound” equivale a feedback claro.
- O cenário extremo de efeito já ativo/atributo no teto deve ser conferido por item; os caminhos genéricos mostram mensagens de efeito não suportado, mas não foi jogada cada combinação de status/item/espécie/andar.

## Verificação concreta dos sons

57 nomes/selectors de RetailSfx avaliados por metadados:54 possuem AudioClip válido no caminho numérico,3 não. AssetMode.Load dos3 foi repetido em Classic e Reimagined (somente campo de estilo em memória, restaurado finalmente):

| Cue | Resultado | Impacto |
|---|---|---|
| AttributeIncrease /616 | NULL em ambos | P03: usado no bônus de vida/MP com erva/Pita/BigPita |
| TrapSlow /615 | NULL em ambos | Usado em ResolveViperAttackDowns: falta esse som de redução de ATK; log existe. É ação do inimigo, registrada como achado adicional, fora da lista estrita de comandos do jogador |
| TrapTrigger /614 | NULL em ambos | Nome do enum sem consumidor PlayRetailSound ativo localizado; NÃO concluir que todas as armadilhas estão silenciosas. Arquivos Trap614/Trap615 existem, mas não correspondem às chaves numéricas usadas por esse executor |

Arquivos existentes, seus metadados e resolução não foram alterados. Cues válidos não foram reproduzidos em áudio durante esta auditoria.

## Evidências e reprodução

- Validation/PlayerFeedbackAudit/control-sites.csv: todos os170 pontos encontrados (inclui definições); scan.py reproduz o levantamento.
- source-hashes.json/check-snapshot.py: nenhum script mudou durante o levantamento.
- Hover.cs e button-normal/hover/selected.png: método real em objeto inativo/EditorWindow. Normal→hover:606 pixels do TEXTO mudam por estilo herdado;0 pixels do chrome à direita. Normal→selected:14080 pixels mudam, controle positivo. Não afirmar “zero feedback de hover”; falta destaque próprio consistente da área clicável.
- audio-result.txt/audio-resolved.txt: metadados e resolução de cues acima.
- Editor conectado, Edit Mode, sem erro de compilação e Console atual0erros/0avisos ao final. Nenhum runtime alterado; não houve build.
- CODE_INDEX consultado antes do Graphify. Graphify MCP repo tecbravin/azure-dreams-reimagined commit70b42df; CLI uv trampoline falhou. Subagente graph_explorer fez mapa de gameplay read-only. GRAPH_REPORT local é antigo/parcial, não foi usado como prova de ausência de feedback.
- Skill consultado: using-unity > craft-game-floors > game-feel.md. O skill sugere resposta visual+sonora em100ms; esse valor NÃO foi imposto ao projeto nem alegado como medido. Aqui vale o critério do pedido: um retorno perceptível apropriado à ação.

## Próximo passo

Implementar, se solicitado, primeiro F01/F02/F03 (recusas), F04 (pulso curto de turno sem aumentar pausa), P03 (resolver som616) e P01/P02 (hover/pressão compartilhados). Em seguida apostas/ordenação/Sand e avisos de limites. Depois uma rodada real em PC+mobile para validar percepção, não apenas presença de chamadas.
