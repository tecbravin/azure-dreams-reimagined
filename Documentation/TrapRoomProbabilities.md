# Trap rooms: probabilidades do PDF

Referência fornecida pelo usuário: `References/Azure-Dreams-trap-rooms.pdf`, páginas2–4. Conferida contra `azure-dreams-decomp-master/src/dungeon/level/generate.c`, funções `choose_random_region_feature` e `place_room_trap_records`.

O gerador Retail já faz um sorteio0–255 por sala. Resultado4 cria sala de armadilhas somente se o lock de1(sala especial)/2(itens)/4(armadilhas) está livre. Não aplicar uma segunda rolagem ou um percentual fixo por andar. Para n salas e sem redesenhos, P=⅓×(1−(253/256)^n):6salas≈2,28%;10salas≈3,71%. Redesênio de salas pode aumentar levemente as chances, como descrito no PDF. Layouts fixos não passam por esse sorteio.

A falha do remake era de integração: RetailTowerFloor.RoomTraps nunca chegava a TowerItemTrapManager. SpawnTraps agora registra esses dados antes da passagem normal e preserva suas posições/tipos, mesmo quando excedem o limite usual da passagem normal. As armadilhas da sala ocupam o orçamento de slots antes das normais; máximo32. Conflitos com escadas, itens e tiles não caminháveis são descartados, sem nova tentativa; não reproduz o bug destrutivo da visão de Beldo ou armadilhas em paredes.

Cada sala rola special&255;0 produz apenas ID7(Bomb), chance1/256 condicional. Tentativas=min(area/8+bonus0..7,28)+1; sorteio de tipo1..19 por tentativa. Agora IDs6/19(raridade3) são descartados e cada trap marca TILE_HAS_OBJECT0x20, evitando empilhamento. ID/nome/raridade conferidos diretamente em SLUS_006.14 RAM0x80072CD0,20linhas de12bytes; hash e extração em Validation/TrapRooms/source.json. A frequência das armadilhas comuns fora da sala continua seguindo o comportamento anterior do projeto.

Validação: Validation/TrapRooms/Validate.cs verifica1024sorteios de conteúdo, salas só de bombas,9sequências de trava compartilhada e17tipos nativos realmente registrados no manager. Consulta result.json para evidências finais. Sem PlayMode ou gravação de saves.

Resultado final: todos os testes específicos passaram; regressão TowerItemTrapManagerTests20/20 passou; compilação sem erros. O teste aguardou o usuário sair de Play e fechar o modal de cenas modificadas.
