# Pulunpa: seleção da variante

Em `src/dungeon/monster/pulunpa/spawn_pulunpa.c`, o inimigo de flags baixas zero recebe o segundo conjunto de quadros e `unk_A4.bytes[3] = 1` quando `entity_spawn_variant_code >= 10`. O caminho normal e os aliados usam o primeiro conjunto. O teste de sono é separado e a atribuição posterior pode substituir a tabela de direção.

`src/dungeon/item/spawn_floor_monster_from_table.c` copia o segundo byte da entrada da tabela para `entity_spawn_variant_code`. Portanto, no spawn de chão o valor vem da tabela, não de um sorteio exclusivo do Pulunpa. `src/dungeon/monster/pulunpa/select_variant_object_data.c` e `select_variant_object_data_when_positive.c` voltam a escolher o callback pelo byte A7 após a transição.

## Gatilho confirmado em 19/12/2026

O segundo byte é o nível de nascimento. No DUNGEON.BIN, os 16 pares por andar começam em (0x3F5E + andar - 12310) * 2048. Para a espécie 0x15, 1F e 3F só têm nível 1. No 21F há duas entradas de nível 1 e uma de nível 16 (índice 15). No 22F são quatro de nível 1 e uma de nível 16 (índice 4). Portanto o andar por si só não seleciona a variante.

O inimigo de nível 10 ou superior começa com A7=1 e A8=0. actor/select_creature_action_and_target.c:1091 escolhe 0x8009 com Koh à frente nessa condição. monster/pulunpa/set_map.c:169, caso 9, usa scan_angle.c:40 para procurar Koh e um familiar elegível nos oito vizinhos do Pulunpa (flags14 com 0x4000 e sem 0x20000000). Sem eles ocorre a ação alternativa.

A tabela de poses é 0x80176348 e a ação resultante é 0x17. A entrada 0x801763E0 + 0x17 * 4 em DUNGEON.BIN (13510696 - 0x176028 + 0x17643C) aponta para 0x80176028, advance_actor_transition_state.c. As mensagens a partir de 0x80176440 identificam o collar-jack. O familiar volta para a bolsa e Pulunpa assume seu colar, passa para o lado do jogador, gasta 8 MP e grava o índice do colar + 1 em A8. São estados, não números de quadros. Diagnóstico do original, sem adicionar a mecânica ao remake.
