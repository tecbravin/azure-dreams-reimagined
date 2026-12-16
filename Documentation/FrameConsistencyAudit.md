# Auditoria de consistência de quadros — 2026-12-14

Auditoria estática; nenhum runtime/configuração foi alterado e não houve build,
Play ou medição em dispositivo. Graphify CLI falhou (`uv trampoline failed to
canonicalize script path`); MCP estava indexado no commit 70b42df (11/12). O
índice oficial e o código/configuração atuais foram conferidos diretamente.

## Achados

1. **O ritmo de apresentação já limita saltos, mas só no relógio escalado.**
   `TowerGameController.FramePacing.cs:16-26` define
   `Time.maximumDeltaTime = 0.1f`; isso limita `Time.deltaTime` depois de uma
   travada, ao custo de desacelerar a simulação quando FPS cai abaixo de 10.
   A proteção não limita `Time.unscaledDeltaTime`. Há muitas animações e
   corrotinas de cena que avançam diretamente com esse relógio (por exemplo
   `TowerGameController.cs:600/614`, `TowerGameController.Entrance.cs:105`,
   `TowerGameController.PrologueChoreography.cs`). Uma pausa de GC/carga pode
   portanto saltar etapas dessas animações mesmo quando o movimento escalado
   está limitado. Próximo passo seguro: instrumentar e reproduzir hitch por
   categoria antes de propor um relógio de apresentação limitado; não aplicar
   clamp global a temporizadores de UI, música ou duração de diálogos.

2. **A cadência vem de políticas diferentes por plataforma/qualidade.**
   `ProjectSettings/QualitySettings.asset` define `vSyncCount=0` em Very Low/Low
   e `1` em Medium–Ultra. Os padrões por plataforma são Android/iPhone=Medium,
   WebGL=Low e Standalone=Ultra. `ApplyMobileProfile` aplica 30/60 FPS no perfil
   mobile por preferência; desktop e WebGL não definem `Application.targetFrameRate`
   no código do jogo. Isso pode ser intencional (o WebGL deixa o navegador
   conduzir o loop), mas significa que o frame pacing atual não é uniforme entre
   presets/plataformas. Medir tempos de quadro nos presets reais antes de
   unificar VSync ou impor cap; uma alteração cega pode piorar latência ou
   tearing.

3. **O aquecimento de shaders usa contagens fixas, não orçamento de tempo.**
   `WarmUpRendering` cede a cada120 materiais examinados e desenha até6
   materiais por frame (`TowerGameController.FramePacing.cs:34/102/124-135`).
   Custo de exame/desenho varia por material/driver, então a contagem não
   garante frame de título dentro do orçamento. Se a subida da câmera/menu ainda
   apresentar picos, trocar a etapa por orçamento curto de milissegundos e
   manter os yields entre lotes; validar que não transfere o pico para a entrada
   na cidade/torre.

## Plano de medição

- Capturar `FrameTimingManager`/Profiler: CPU, GPU e frame time P50/P95/P99;
  marcar warm-up, cidade, interiores e torre.
- Repetir em WebGL browser (60/120Hz, aba visível), Windows Standalone, Android
  e iPhone; mobile em 30 e 60 FPS e configurações gráficas padrão/Low.
- Incluir carregamento local frio/quente e primeira apresentação de shader;
  separar picos únicos de variação contínua.
- Só depois escolher mudanças: budget em ms para warm-up; relógio limitado por
  animação onde hitch causar salto; política explícita de cap/VSync por
  plataforma/preset. Comparar P95/P99, CPU/GPU e resposta de input, sem usar FPS
  médio como único indicador.

Sem perfil executado, os itens acima são riscos/oportunidades derivados da
configuração e dos caminhos estáticos, não confirmação de que o usuário veja
cadência irregular nem de ganho esperado.
