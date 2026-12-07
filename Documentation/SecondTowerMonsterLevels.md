# Níveis de monstros da segunda torre

Auditoria de 2026-12-05: a progressão de geração normal corresponde à regra da decompilação do original, com uma proteção deliberada no nível99. Nenhum valor de balanceamento ou código de runtime foi alterado nesta auditoria.

## Regra e fontes

`setup_dungeon_floor_encounters`, ramo `state == 2`, em [generate.c](../../azure-dreams-decomp-master/src/dungeon/level/generate.c), linhas1038–1157, monta16 entradas em quatro grupos de quatro. No primeiro andar são sorteados quatro grupos. Ao subir normalmente, os grupos2/3 do andar anterior tornam-se0/1, preservando espécie e nível. Dois grupos novos recebem `andar + (random & 1)`. Não há uma tabela fixa de níveis por espécie para cada andar da segunda torre.

No projeto, [TowerGameController.SecondTower.cs](../Assets/AzureDreams/Scripts/TowerGameController.SecondTower.cs), métodos `RollSecondTowerMonsterGroups`, `RollSecondTowerGroup`, `RollTowerSpecies` e `SecondTowerMonsterLevel`, aplica essa regra. Os andares internos41–140 são exibidos como1–100; o nível usa o número exibido, sem somar os40andares da primeira torre.

[CreateTowerEnemy](../Assets/AzureDreams/Scripts/TowerGameController.Experience.cs) passa o nível do grupo a `TryGetLevelStats` e `ApplyFreshStats`, que define `ActorRecord.Level`. Spawns iniciais, reforços e Monster Dens passam por `RollTowerSpecies` e essa mesma criação de inimigos; a escolha do grupo distingue espécies duplicadas com níveis diferentes. Ovos/familiares, comandos de debug e outros overrides explícitos não são geração normal por andar.

## Faixas durante uma subida contínua

A faixa reúne todos os resultados possíveis; não significa que cada andar individual apresente os três níveis.

| Andar exibido | Níveis possíveis no projeto |
|---|---|
|1|1–2|
|2|1–3|
|10|9–11|
|40|39–41|
|98|97–99|
|99|98–99|
|100|99|

Para2–98, a faixa geral é `andar−1` a `andar+1`: a parte inferior vem dos grupos herdados. As faixas dos100andares, incluindo os pedidos brutos do original e o limite seguro do projeto, estão em [expected-level-ranges.csv](../Validation/SecondTowerLevels/expected-level-ranges.csv).

## Exceção deliberada no topo

Os dois grupos novos do original não limitam o pedido a99. No99ºandar podem pedir nível100. O loop de [spawn_floor_monster_from_table.c](../../azure-dreams-decomp-master/src/dungeon/item/spawn_floor_monster_from_table.c), linhas128–143, tenta continuar subindo um ator que já atingiu o limite99 e pode travar. A decompilação registra o caso em [BUGS.md, B016S](../../azure-dreams-decomp-master/docs/BUGS.md).

O projeto limita o pedido antes de criar o monstro. Portanto, não reproduz o pedido bruto inválido nem o travamento. Isso é uma correção de segurança existente, não uma mudança feita nesta auditoria.

## Validação e limites

[Validate.cs](../Validation/SecondTowerLevels/Validate.cs), executado no Editor parado, testou32sementes ×100andares:12.800grupos,12.800atores criados pelo grupo selecionado e12.800seleções aleatórias reais seguidas da criação. A herança de níveis passou em todas as transições, assim como957seleções de grupos em468andares com espécie duplicada. Níveis observados1–99; a primeira torre não usa os níveis da segunda e override explícito17 foi preservado. Resultado completo: [validation-result.txt](../Validation/SecondTowerLevels/validation-result.txt).

A comparação usa as regras do código original; não executa a ROM em emulador nem exige a mesma sequência de espécies de uma seed no PS1. O teste não constrói mapas nem conduz a partida. O caminho principal é a subida contínua; entrar diretamente em um andar sem os grupos anteriores faz o port sortear quatro grupos novos, conforme sua regra de recuperação. Equivalência de salvamento/restauração do original não foi auditada aqui.

Compilação `up_to_date`; Console sem erros/warnings. Sem Play, PlayerPrefs ou gravação de saves. Graphify consultado, indisponível por erro de canonicalização do uv; o índice oficial localizou os responsáveis. Hashes das fontes em [source-hashes.json](../Validation/SecondTowerLevels/source-hashes.json) permitem conferir a ausência de alterações nos arquivos auditados.
