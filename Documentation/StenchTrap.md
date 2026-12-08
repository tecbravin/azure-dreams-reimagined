# Armadilha de fedor / Stench

Adição ao remake solicitada pelo usuário em 2026-12-07; não é apresentada como uma armadilha original extraída.

- Reduz CurrentAttack e CurrentDefense em 1, com mínimo de 1. Não altera BaseAttack/BaseDefense nem EffectiveAttack/EffectiveDefense.
- Dura até curar os atributos ou sair da torre, conforme escolha do usuário. Usa RestoreAttack/RestoreDefense/RestoreConditions existentes; FinishManagedTowerRun restaura os membros da equipe antes de salvar.
- Ativa sobre Koh, familiares e monstros pelo mesmo TriggerTrapFor das demais armadilhas. Fica desativada após disparar; pode ser rearmada pelas regras existentes.
- Entrou na pool comum a partir do andar 3, preservando os andares iniciais restritos a Slam. Salas de armadilhas podem sortear ID20; sala especial só de bombas continua intacta. IDs nativos6/19 continuam excluídos. O sorteio dessas salas passou de19 para20 candidatos para incluir a adição; isso é uma adaptação, não uma distribuição original.
- Enum anexado ao fim para preservar valores anteriores e inclusão automática no menu de debug.
- Redesigned: imagem fornecida ../_Redesigned assets/traps/stench.png copiada sem alterar pixels para Resources/Reimagined/Tower/Traps/Stench_trap.png, importada no máximo512. Classic: reutiliza o ícone nativo de veneno, sob caminho Stench_trap, sem alegar uma arte original de fedor.
- Sem som novo: não foi localizada uma fonte nativa para esta armadilha adicionada.

Validação registrada em Validation/StenchTrap; não conduzida partida nem gravados saves.

Compilação no Editor: 0 erros e 0 avisos. Fixture isolada:172 verificações aprovadas (aplicação, baselines, consumo, rearmamento, mínimo1, cura e rotação da pool). Arte Classic80x56 e HD512x512 carregadas; transparência da fonte confirmada. Sem captura de partida ou build.
