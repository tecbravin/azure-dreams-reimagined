# Correções dos valores de IA — 2026-12-05

Implementação posterior à auditoria `MonsterBehaviorAudit.md`. Valores confirmados substituem as aproximações; isto não certifica paridade integral de todas as animações, estados e decisões das 46 espécies.

| Área | Correção aplicada | Fonte |
|---|---|---|
| Sono inicial | 50%, Naplass sempre; duração32..63; SleepProof preservado; spawns especiais continuam usando seus gates anteriores | factories nativas, incluindo `monster/naplass/create_actor_with_kind_parts.c` |
| Exaustão | Menos de1MP inteiro, incluindo fração restante | seletor nativo, `mp_value.parts.whole` |
| Kewne | Mínimo1MP na primeira torre, conservando fração; segunda torre sem mínimo | `actor/spend_actor_mp.c` |
| Cegueira | Limpa percepção e rota | `item/state/update_actor_proximity_flag.c` |
| Chances especiais | Sorteio único por ator, não novo sorteio a cada turno elegível; Volcano volta de1/6 para1/32 | `actor/state/roll_actor_flag_once.c`, seletor por espécie |
| Magias selvagens | Gate único1/4; alcance/tipo/efeito extraídos do executável; distância1 permitida; MP positivo pode pagar custo maior que saldo | `actor/ability_eligibility.c`, SLUS RAM0x8006DE24/file0x41624 |
| Magias ocultas | Mantida regra anterior de apenas magia inata no selvagem; sem reativação das ocultas | decisão anterior do projeto |
| Garuda | Resistência/altura avaliadas por candidato; vermelho imune não impede examinar azul | seletor linhas637..669 |
| Direcionais | Dreamin/Zu/Mandara/Noise/Cyclone exigem o vizinho da direção atual; Noise não exige mais que alvo conheça magia | seletor por espécie |
| Tyrant/Killer | Removidos fatores provisórios1,3/1,5; custos8/16MP preservados; Killer usa Luck255 temporária restaurada no finally do combate | callbacks nativos Tyrant/Killer |
| Golem | Soco resolve ataque físico; custo explícito8MP deixa de dobrar para16; custo ordinário2MP preservado | `monster/golem/advance_multi_stage_actor_effect.c` |
| Saber/Snowman | Reconhecem obstáculos0x33..0x36; golpe sem fator provisório1,5 | seletor993..1007, `monster/saber/process_nodes_at_target_tile.c` |
| Quick | Talento, além da identificação do Picket, concede velocidade; override Slow preservado | talentoQuick; ainda usa scheduler existente |
| Barong | Categoria uniforme1..19, depois subtipo,16tentativas; exclusões das flags0x10; sem ovos/moedas/bonificação aleatória; bolas flag0x80 e parâmetroceil(nível/16), AcidRain1 | `monster/barong/select_random_replacement_item.c`, grupos RAM0x80073414 |

## Evidência

`Tools/extract_monster_ai_native_tables.py` regenera `Validation/MonsterAiParity/native-tables.json` diretamente de `../SLUS_006.14` e registra SHA256. Runtime mantém os bytes de efeito/tipo/alcance e contagens/exclusões correspondentes, sem carregar strings ou ponteiros do executável.

`Validation/MonsterAiParity/Validate.cs`: PASS17.134 verificações; inclui4.096 sorteios Barong, metadados nativos, sono, cegueira, Quick, MP, latch e seletor real de magia (distância1/4/5, saldo1MP e fração). Fixtures inicialmente corrigidas: sono é gravado no slot3, efeito é coluna1 da tabela, ceil(32/16)=2. Nenhuma dessas falhas era erro do runtime.

Regressões: SequentialTurns5casos/37checks, WindCrystalTurn e FamiliarAiOrder passaram no Editor parado. Compilação passou. Sem Play Mode, saves ou build; teste visual/comportamental da partida não executado.

## Diferenças de mecânica que continuam abertas

- ~~SchedulerQuick~~ (2026-12-09): monstros acelerados (status Speed positivo, Picket, talento Quick) agora tomam uma segunda decisão completa numa fase própria (`QuickMonsters`, depois de todos os monstros); a casa extra grátis de `ApplyFastMovement` foi retirada para monstros, exceto a fuga de dois passos do ladrão. Ladrão com item roubado não recebe a segunda decisão. Koh e familiares acelerados continuam com a casa extra. A ordem exata do scheduler nativo (contador de turnos pendentes por ator) não foi transliterada.
- Rotação nativa de slots não reproduzida: mantida política de apenas magia inata no selvagem. Score cíclico e estados nativos não totalmente portados.
- Tyrant (2026-12-09): a fúria é uma ação própria (`tyrant/handle_kill_actor_clear_flags...` + `run_the_actor_s_eight_step_sink...`): sorteio único 1/32, só ciente do Koh e ainda não furioso; mensagem e som 0x51C, sem custo de MP; depois todo golpe usa a preparação furiosa, som 0x809 e custa 8 MP (`advance_a_timed_actor_animation_applies_completion_effects.c`), sem multiplicar o dano. Os dois pulos da transformação usam a pose de magia; o status 0x1A (8..15 turnos, sem efeito identificado) não foi portado. Killer recebeu elevação/poses completas em 15/12; a fase55 Classic foi recuperada de108peças dinâmicas em16/12; HD ainda adaptado (SpecialEffectsPresentation.md).
- ~~Stealth~~ (2026-12-09): a invisibilidade só termina quando os monstros do andar são revelados (flag de andar 4 = `FLOOR_MONSTERS_VISIBLE`: Lupa de monstros, Lupa total, Óculos-estrela; `update_entity_callbacks_and_floor.c`); atacar ou levar dano não revela mais (em `effect/screen/change.c` o Stealth invisível ataca como atacante normal). Com o andar revelado ele não some (seletor) e não nasce invisível. O fade-in de 10 quadros vira troca imediata da transparência.
- ~~Manoeva~~ (2026-12-09): o disfarce depende do nível de nascimento (`spawn_manoeva.c`, byte +0xAC): nível < 10 não copia, 10..19 só itens do chão, 20+ monstros (espécies 1..45, nunca outra Manoeva) e itens. Selvagem só tenta quando não tem alvo para enfrentar (`check_forward_target`), copia o que está na casa à frente, sem sorteio e sem exigir ver o Koh. Substitui o limiar de andar 16, que era um palpite do agente. A divisão/visual e a reversão ao atacar/levar dano (pedido do usuário) não mudaram; familiar Manoeva usa o mesmo limite de nível e mantém o sorteio 1/16.
- Pulunpa: reação especial exige variante nativaA7/A8; não ativada indiscriminadamente nos Pulunpas comuns.
- Garuda (15/12): aproximação/subida/pouso/separação dos dois atores implementados, com callback de sobrevivência e cancelamento; altura/curva adaptadas (SpecialEffectsPresentation.md). U-Boat (2026-12-09): submerso, ao decidir golpear emerge e o golpe acontece no mesmo turno (`begin_actor_exclusive_action` modo 1 não encerra a ação); sem MP emerge e o turno acaba (modo 0). A decisão de golpear continua aproximada por "Koh a 1 casa".
- Glacier (2026-12-09): dano do bloco de gelo pela rotina de magia (`apply_attack_power_and_element_effects(alvo, 7, nível, …, 2)`), com afinidade de água contra o elemento do alvo/escudo; sem elemento o valor é o mesmo de antes.
- Blume: duração/comando; Zu: correspondência do estadoAI; Kraken: gates completos; Baloon: algoritmo de destino continuam sem certificação integral.
- Picket não foi refeito. Pedidos anteriores de fuga a pé, Viper caminhar até ovo, drenoWeadog e magias ocultas permanecem.

Próximo passo concreto para paridade adicional: portar o scheduler de duas decisões e os estados de ação nativos (Tyrant/Pulunpa/Stealth/U-Boat), com fixtures de transição; não trocar esses estados por chances ou multiplicadores inventados.
