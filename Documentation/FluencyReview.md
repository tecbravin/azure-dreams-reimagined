# Revisão de conforto e fluidez — 2026-12-11

## Implementação concluída — 2026-12-11

As seis oportunidades abaixo foram implementadas, junto das correções de feedback já aprovadas. Evidências e detalhes em Validation/FluencyPolish/README.md. Buffer único100ms; prefetch mobile do prédio próximo8MiB comprimidos; histerese2tiles/22tiles; decode adaptativo0,5..6ms; cache de medida/GUIContent; barras150ms sem atrasar gameplay. Compilação e testes isolados PASS, sem benchmark de FPS em partida. O restante deste relatório preserva o diagnóstico anterior à alteração.

Auditoria de código, sem alteração runtime, Play, build ou saves. Não constitui benchmark de FPS nem teste físico de celular.

## Oportunidades novas, por prioridade

1. **Comando curto próximo ao fim do turno.** TowerGameController.cs:650–680 retorna quando `wasBusy` era verdadeiro; encadeia apenas movimento mantido. Um toque de ataque/levantar nesse quadro se perde. Proposta: guardar uma única intenção durante uma janela curta final (inicialmente 100 ms, valor proposto), cancelar ao abrir menus, mudar área, morrer ou perder foco; revalidar alvo e estado ao executar. Não enfileirar múltiplos ataques nem executar depois de uma conversa. Ganho de resposta provável; medir latência e testar ações acidentais.
2. **Download próximo da porta no celular.** StreamedTextures.cs:284–288 retorna true sem iniciar prefetch se MobileProfile.Active. O catálogo avança, mas o download antecipado é ignorado. A proteção de memória/dados é deliberada. Proposta: opção de antecipação limitada, só construção próxima, uma transferência por vez e orçamento pequeno de bytes comprimidos; não decodificar todos os interiores. Medir numa build/aparelho antes de escolher orçamento; não ligar downloads gerais indiscriminadamente.
3. **Evitar troca constante do interior prioritário.** ProximityPreload.cs:54–88 escolhe a porta mais próxima num raio18, a cada0,5s; qualquer troca reseta índice0, sem margem de permanência. Cache impede duplicar blobs, mas andar entre portas pode alternar a prioridade. Proposta: manter prioridade até a outra entrada ficar claramente mais próxima; entrada efetiva no prédio sempre vence. Não foi medido travamento causado por isso.
4. **Orçamento de conversão conforme FPS.** StreamedTextures.cs:736 fixa SoftDecodeBudgetMs=6.0. A conversão já é repartida; não é necessário reinventar esse sistema. Proposta: orçamento menor quando há movimento/60FPS e uso da folga real do frame, conservando urgência dos assets visíveis. 6ms equivale a cerca de36% de16,67ms (60FPS), mas não prova estouro de frame. Comparar P95/P99, tempo até textura e memória; reduzir cegamente também pode atrasar a exibição.
5. **HUD sem pequenos objetos repetidos.** PartyVitalsHud.cs:100 mede `new GUIContent("888/888")` em cada desenho de cada cartão. As strings dos números já têm cache. Proposta: guardar GUIContent e largura medida, invalidando ao mudar estilo/fonte/escala. Ganho unitário pequeno; verificar GC.Alloc antes de priorizar sobre carregamento.
6. **Transição visual das barras de vida.** PartyVitalsHud.cs:135–138 usa fração real diretamente. Proposta opcional: animar apenas preenchimento por cerca de120–180ms, com número/status e regras de HP atualizados imediatamente; nunca atrasar turno. Valor é proposta de acabamento, não valor do original. Validar legibilidade de dano/cura e opção de movimento reduzido.

## Pendências já solicitadas, não novidades

Continuam pendentes as correções aprovadas da auditoria PlayerFeedbackAudit: levantar sem alvo com gesto/som (turno na torre), ordens inválidas, cue616, Sand sem equipamento, hover/pressão, limites do manual, indicador baixando e cancelamento por timeout. Roleta já impede iniciar pelo caminho principal quando aposta0; falta resposta explícita e guarda central. Botão da moto nos interiores foi concluído separadamente.

## O que preservar

Caminhada conjunta Koh/familiares, aceleração sem inimigos próximos, suavização dos passos dos monstros, gestos de câmera, arrastar listas, descrições por toque e opções de botões/FPS já existem. Não apresentá-los como melhorias novas.

## Próxima medição

Capturar P95/P99 dos frames e picos acima33/50ms: andar pela cidade, aproximação/entrada em prédio frio e quente, invocação da moto, entrada na torre, primeiro ataque/magia e troca de andar. Separar download, decodificação, upload GPU, GC e montagem de cena. ProfilerSessionCapture já existe; precisa de nova captura autorizada pelo dono ou player isolado sem saves. O registro anterior de hitch não comprova desempenho da versão atual. Safari memória permanece sem medição física.

Referências de processo consultadas: skills optimize-web/SKILL.md e craft-game-floors/references/game-feel.md; valores de acabamento acima são propostas, mantendo os sistemas próprios do projeto. Graphify consultado no repositório tecbravin/azure-dreams-reimagined; resposta desta busca foi genérica, então achados sustentados pelo código local atual.
