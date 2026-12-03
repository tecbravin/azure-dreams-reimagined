# Soilclaw arcade: direções e visibilidade

Correção2026-11-30 substitui a direção inferida pela câmera. Fonte original: `src/town/minigame/update_actor_movement_animation_collision.c` estado0: typeA0<2 ativa flags1(espelhoX); tipo par seleciona D_800F7DD4(traseira), ímpar mantém D_800F7DFC(frente); reação D_800F7D64. Slots0/1 espelhados,2/3normais, em ambasasversões. Índice passado por BeginArcadeGame através de ArcadeCreatureView.SetSoilclawSlot.

Material SoilclawSprite exclusivo do minigame usa filaTransparent+10 e ZTestAlways para que os billboards não sejam cortados pelas placas pretas do cenário, seguindo a intenção do depth_bias explícito do original. Inclui alpha e flip do SpriteRenderer. Não alteraTakopoo nemmonstrosdatorre. Limite:desenha Soilclaw na frente da geometria durante o minigame, mantendoHUDsobreposto.

HUD ativo reduzido450x108→390x60, deslocado para canto inferior. Instruções já são dadas antes da partida; painel conserva título,pontos,recorde e progresso. Resultados mantidos.

Validação em Validation/SoilclawFacing; objetos isolados,semPlay/saves.

## 2026-11-30 — Toupeiras azul/rosa com orientação da amarela (Codex)

ArcadeOriginalSpriteView.PresentFrame: na câmera fixa do arcade, slot3 é superior esquerdo (amarelo), slot0 superior direito (azul), slot2 inferior esquerdo (rosa), slot1 inferior direito. Azul e rosa agora usam a mesma sequência frontal sem espelho da amarela; slot1 mantém seu espelho anterior. Alteração atende orientação explícita do usuário e substitui nesses dois slots o mapeamento nativo anterior. Aplica Classic e Redesigned; frames/reação para cima, pontuação e tempos permanecem. Fixture Validation/SoilclawFacing/Validate.cs atualizada para esperar frame7/frente nos quatro slots e espelho somente no1. Backup em MatchingYellow. Compile/Console0erros0avisos e diff-check passaram. Não conduzi Play; teste visual/fixture isolada não executados nesta alteração de mapeamento. Sem novas classes/métodos/dependências: não exige reconstruir grafo/índice.
