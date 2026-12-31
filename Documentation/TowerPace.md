# Ritmo da torre com e sem monstros perto (pesquisa, 2026-12-30, Claude)

**Implementado em 2026-12-30** (A+B+C, ver CLAUDE.md): 148 ms por casa com monstro andando perto. Abaixo, a pesquisa anterior.

Medido por `Validation/PartyWalking/Pace.cs` (Edit Mode, direção segurada, 41 passos, 60 fps):

| Situação | ms por casa | Koh parado |
|---|---|---|
| Nenhum monstro perto | 128 | 0% |
| Monstro perto, dormindo | 212 | 8% |
| Monstro perto, andando | 309 | 37% (paradas de 117 ms) |
| Picket perto (dois passos) | 407 | 52% (paradas de 217 ms) |

## Causas
1. Fases em fila (`AdvanceSequentialTowerTurn`): Koh e familiares andam, só depois os monstros andam (metade do passo cada fase, mais uma fase para os rápidos).
2. Passo mais longo perto de monstro (0,16 contra 0,111, antes do fator 0,85 da torre) e 0,22 quando alguém pula degrau (`TurnHasHop`).
3. Com monstro a até 5 casas o passo seguinte não é emendado (`Update`, só `_quickTowerStep`/corrida) e a sobra de tempo (`_turnCarry`) é descartada: 1 a 2 quadros parados por casa.

## Original (decomp)
Movimento e ação são contados separados: `pending_movement_count` e `pending_action_count`. `has_pending_actor_or_turn_action`, que segura a vez de um ator, olha as ações e não os movimentos; cada monstro tem seu próprio contador de passo (`update_actor_movement_to_tile`). Leitura: os passos se sobrepõem, só golpes e magias esperam a vez. Não conferido num emulador.

## Proposta
- **A.** Passos juntos: a lógica continua na ordem pedida (Koh, familiares, monstros), mas monstro que só anda anda durante o passo do Koh; golpe, magia, roubo e armadilha continuam depois da chegada.
- **B.** Emendar o passo segurado também perto de monstros, guardando a sobra de tempo; parar quando Koh leva dano ou um monstro novo aparece.
- **C.** Passo perto de monstro de 188 para ~150 ms, sem alongar por degrau.

Estimativa com um monstro andando: A+B ~188 ms por casa; A+B+C ~150, sem paradas. Turno com golpe continua com a pausa do golpe.

## Meio-termo (monstro andando no mesmo passo do Koh): **implementado em 2026-12-30**
`Validation/Pace46/Mid.cs`: o monstro decide logo que o passo do Koh é confirmado, já com a casa de chegada. Em 6.000 turnos (4 espécies): nenhum golpe no vazio quando o Koh se afasta, sempre golpe (nunca passo) quando ele encosta num monstro acordado, nunca os dois na mesma casa. Golpe e magia devem ser desenhados só depois da chegada.
Exceções que precisam manter a ordem atual, porque a casa final do Koh ou do familiar só se sabe na chegada: gelo safira, armadilha acionada (teleporte etc.) e U-Boat da Selfi.
