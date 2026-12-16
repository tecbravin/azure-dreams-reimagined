# Apresentação dos efeitos especiais — 2026-12-16

Implementação das quatro pendências de `ArtGenerationPending.md`. A apresentação usa o relógio da fase do turno, sem adquirir controle do jogador ou iniciar uma coroutine independente. Cancelamento, troca de andar e desativação do controlador limpam os efeitos e restauram posições transitórias.

## Garuda

`GarudaAbductionPresentation` e `TowerGameController.SpecialEffectPresentation` substituem o teleporte instantâneo de `TryGarudaAbduct` por aproximação, subida, transporte, descida e separação dos dois atores. A fonte é `monster/garuda/update_garuda_paired_move.c`: fases de 12/16/8/8 ticks, som `0x802` na decolagem, custo de 1 PM e pouso em duas casas adjacentes livres com a mesma altura. A mudança lógica das células ocorre ao resolver a fase, apenas se ambos sobreviverem e o destino continuar disponível.

Altura de quatro unidades, curva de voo e encaixe de .55 unidade são adaptações à escala do remake. A seleção prefere outra sala; se não houver par disponível, aceita um par na mesma sala. Não foi observada a sequência integral no player.

## Killer

`MonsterTurnSpriteView.KillerSpecial` apresenta o golpe especial com elevação e poses completas existentes, preservando as regras de dano e PM. Tabelas direcionais originais recuperadas de `DUNGEON.BIN` em `0xFFE890`, `0xFFE898` e `0xFFE8A0`, no overlay `bank_ffb000` (VMA `0x80170800`). Selecionam os grupos 50/55/60, de 4/42/2 ticks. O movimento vem de `monster/killer/advance_directional_lift_effect.c`.

A fase55 foi recuperada em16/12: são **108 peças dinâmicas** de textura, não pixels faltantes no disco. Os offsets precedentes à cadeia só avançam para partes sem flags0x60; a base é `bank + header[3] (0x375C) + offset`. O codec foi portado de `engine/resource/decode_or_copy_resource_pixels.c`. Cinco poses de preparação e25cels especiais foram compostos num atlas indexado128px,768×640, com16px de margem para preservar as lâminas. `MonsterTurnSpriteView.KillerNative` usa os30quadros no Classic, conservando paletas CPU/GPU, pesos de animação e âncora comum. O exportador recusa partes fora da margem e `--check` compara a instalação.

O HD ainda usa suas poses completas existentes com elevação de .32unidade, uma adaptação; as novas30referências permitem criar depois as poses HD exatas. Os dados de extração, hashes e prévias ficam em `Validation/SpecialEffects/KillerVram`, e a reprodução está em `SharedVramEffects.md`.

## Golem

`GolemRocketPunchView` usa os **16 quadros autênticos da animação 0x3F**, frames 303–318 do banco 44_Golem, não o frame corporal 63. Atlas de 384×384 em `Resources/Monsters/NativeEffects/GolemRocketPunch.png`, protegido no pacote base. Os pixels foram comparados com a folha extraída: zero diferenças.

A esfera percorre a linha de ataque e volta, com sete rastros, conforme `golem/create_randomized_offset_object.c`, `update_staged_target_motion.c` e `draw_randomized_shaded_polylines.c`. A trajetória em duas metades e offsets determinísticos dos rastros adaptam a rotina nativa. O dano continua sendo resolvido no final da fase de turno, depois da apresentação de retorno. Corrigida a direção recebida pelo soco para um passo unitário por casa; o chamador selvagem podia passar o vetor completo até Koh.

## Holy Scroll

`HolyScrollCircleView` substitui o quadrado branco por um centro e onze pontos luminosos. `effect/dispatch.c::create_central_and_child_effects` define contagem 11, início angular `0xEA7`, passo `0x155` por revolução `0x1000`, raio de meia casa e tamanhos relativos `0x1800:0x410`. Os filhos têm fases defasadas em cinco unidades. O temporizador de vinte turnos e as regras do Holy Scroll permanecem no controlador.

Glows radiais e cadência são aproximações explícitas (dourado em HD, neutro em Classic). Os recortes dos descritores `D_800777E8`/`D_800DF3B4` foram recuperados com cobertura completa de texels e CLUTs, mas a prévia em quads comuns resulta num ícone e numa faixa de quatro formas, sem reconstruir o desenho nativo completo. Por isso esse protótipo ficou fora do build, em `Validation/SpecialEffects/HolyVram`, e não substitui os glows estáveis. Os caches são separados por estilo, trocam via evento e liberam recursos após a última referência, sem alocações no LateUpdate.

## Validação realizada

Editor 6000.6.7f1 parado, sem Play, build ou alteração de saves:

- Garuda: 23 verificações, incluindo custo, destino, morte, cancelamento e falta de pouso.
- Killer: 1.634 verificações em dois estilos, oito direções e 33 amostras, com sprites válidos e restauração do apoio.
- Killer nativo: mais811verificações de pesos/30cels/CPU/GPU, além de2.405amostras offline nas cinco vistas sem apoio abaixo do idle.
- Golem: 40 verificações, 16 quadros distintos, trajetória, sete rastros, recursos compartilhados, custo e normalização da direção.
- Holy Scroll: 14 verificações, centro/11 luzes, compartilhamento, renovação e expiração no vigésimo turno.
- Holy: mais9verificações de caches simultâneos/troca de estilo/destruição.
- Prévias GPU de Holy Scroll, Golem ida/volta e poses Classic/HD do Killer inspecionadas em `Validation/SpecialEffects`. Console atual sem erros ou avisos.

Estes testes não certificam o ritmo no player nem a geometria nativa completa do Holy Scroll ou as novas poses HD do Killer. O Graphify foi consultado, mas falhou no `uv trampoline`.
