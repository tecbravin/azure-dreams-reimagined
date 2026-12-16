# Auditoria de retorno do controle ao jogador

Data: 2026-12-14

## Resultado

Na leitura estática dos fluxos principais, não encontrei outro caminho normal de ação que mantenha o jogador bloqueado depois da conclusão prevista. Há, porém, uma lacuna de recuperação em transições de interior: `LoadInterior` e `LeaveInterior` ligam `_changingInterior`, que faz `Update` retornar, mas só desligam a flag no fim normal da coroutine. Não há `try/finally` nem reset dessa flag em `OnDisable`. Se a coroutine for interrompida ou falhar depois de ligar a flag, movimento e ações ficam bloqueados.

Isso é um risco de interrupção, não uma reprodução de travamento no fluxo normal. O próximo passo concreto é colocar a liberação da flag e a recuperação do fade em `finally`, com uma fixture de Editor que interrompa cada transição antes/depois da carga e confirme que o input volta.

## Rotas conferidas

- `TowerGameController.Update`: `_changingInterior`, chegada/saída de visitantes, elevador, armadilhas Go Up/Go Down, retorno pela magia, animação de turno, pickup e diálogos têm guards que consomem input enquanto a ação está ativa. O diálogo especial do despertar da Nico é tratado antes do retorno por `_changingInterior`.
- `TowerGameController.NicoMorningWake.cs`: o bloqueio conhecido do despertar foi corrigido anteriormente. Durante o despertar, só a escolha de diálogo autorizada é processada; o golpe tem guardas e `finally`, e visitas/callbacks obsoletos não iniciam uma segunda sequência. A fixture existente registrou 147 checks estáticos aprovados. A build WebGL/touch reportada pelo usuário não foi reproduzida nesta auditoria.
- `TowerGameController.Traps.cs`: Go Up e Go Down liberam flags/fade/altura em `finally`.
- `TowerGameController.ReturnMagic.cs`: `ReleaseReturnMagic` limpa a rotina, pose, fade e flag; `OnDisable` e resets de área chamam essa limpeza.
- `TowerGameController.Elevator.cs` e `TowerGameController.cs`: `ResetElevatorAscent` e `StopTowerEntrance` zeram suas flags; `OnDisable` também resolve apresentação de turno pendente com `TickTurnPresentation(float.MaxValue)`.
- Diálogo de história: `CloseStoryPrompt` limpa speaker/opções; cancelar e escolher passam por essa rotina. Interação com objeto e serviços retornam ao estado `TownIdle` nos caminhos normais.
- Recuperação de foco: `OnApplicationFocus` reseta ações mapeadas e buffers de input, evitando que uma tecla/toque mantido antes da perda de foco permaneça pressionado ao retornar.

## Limites

Foi uma revisão de código e do handoff, sem entrar em Play Mode, sem alterar saves e sem reproduzir a sequência WebGL/touch do dono. Portanto, não certifica cada diálogo, minigame, falha de carregamento ou dispositivo físico. A principal pendência técnica é tornar `LoadInterior`/`LeaveInterior` seguros contra interrupção e validar essa recuperação em uma fixture isolada.
