# Monster Den: geração original

Fontes: generate.c choose_random_region_feature e initialize_random_room_slot; effect/trap.c advance_monster_den_sequence na decompilação local.

O planejamento usa RetailTowerFloor.Dens, com trigger e contador sorteados pelo gerador, em vez de uma segunda rolagem System.Random independente. Resultado1/256 por sala enquanto a trava compartilhada1/2/4 está livre; no máximo uma sala especial/itens/armadilhas por andar. Andar31 desabilita Den pelo flag nativo. Layouts fixos não ganham covis extras inventados.

Quantidade: min(floor(área/4)+bonus0..7,28)+1 tentativas, máximo29. Contador armazenado pelo gerador é inclusivo. Cada monstro sorteia posição na sala até16vezes; perde a tentativa quando todas são inválidas, em vez de preencher uma lista garantida de células livres. Ocupação por atores e terrenos sagrados impede spawn; itens/armadilhas não são excluídos como eram antes. Espécies e níveis continuam usando tabela de encontros do andar. O remake não emula limites de memória/nós de sprites do PS1; por isso falhas de alocação do console não são reproduzidas.

Evidências em Validation/MonsterDenOriginal. Validação no Editor com objetos isolados, semPlay/saves.
