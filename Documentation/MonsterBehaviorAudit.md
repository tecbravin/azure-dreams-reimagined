# Comparação dos comportamentos dos monstros — 2026-12-05

Auditoria do código atual contra a decompilação NTSC-U local. **Picket excluído**: ver `PicketBehaviorAudit.md`. Cobertura: 46 espécies dos IDs1..47, mais chefe/atores e obstáculos separados abaixo. Relatório original estático; a implementação posterior está registrada em `MonsterAiCorrections.md`.

## Como ler os resultados

- **Correspondência parcial** significa que o gatilho ou padrão citado aparece dos dois lados; não certifica a espécie inteira.
- **Diferença confirmada** exige um caminho concreto no original e outro no remake. Não se deduz equivalência apenas de nomes, comentários ou de existir um sprite de magia.
- **Não certificado** identifica detalhes cuja equivalência não foi demonstrada. O resultado é uma comparação estática, não uma reprodução integral no emulador.
- Fontes `N:` são relativas a `../azure-dreams-decomp-master/src/dungeon/`; `R:` a `Assets/AzureDreams/Scripts/`.
- O catálogo `unit_progression.json` identifica a configuração atual. Seu cabeçalho cita fontes comunitárias; ele **não é prova independente de comportamento original**.

## Achados compartilhados

| ID | Resultado e efeito | Evidência |
|---|---|---|
| C1 | **Seleção de magia não equivalente.** O original examina três slots, começando por `turn_counter & 3`, com alcance/tipo por definição e gates próprios. O remake usa apenas `nativeSpellId`, distância fixa2..4, linha livre e chance85/400. Isso muda quando e de onde os conjuradores atacam. Magias ocultas desabilitadas são uma decisão já documentada; não foram reativadas. | N:`actor/ability_eligibility.c`, `choose_usable_ability_or_attack`, linhas181..310; R:`TowerGameController.Movement.cs`, `PrepareMonsterSpell`,776..802. |
| C2 | **Cegueira não limpa o alerta.** No original limpa `ACTOR_PLAYER_AWARE` e a rota. No remake `UpdateAwareness` não consulta cegueira; após curar, o monstro pode conservar conhecimento de Koh fora do alcance de readquisição. Cegueira NÃO implica imobilidade: o retorno2 do seletor original é movimento, não espera. | N:`item/state/update_actor_proximity_flag.c`; R:`TowerGameController.ActorAI.cs`, `UpdateAwareness`,58..75, e `Movement.cs` chamada antes de obter `blind`. |
| C3 | **Sono ao nascer difere.** Fábricas normais verificadas usam `rng & 1` (50%, se flags de spawn permitirem e sem resistência) e duração `(rng & 0x3F) | 0x20` =32..63. Naplass normal nasce dormindo sem esse sorteio. Remake unifica em10% e8..40; exclui tutorial e spawns com nível explícito. Essas condições impedem dizer que todo spawn nativo tem50%. | N:`monster/stealth/create_mode_configured_actor_object.c:44..59`, `monster/naplass/create_kind_actor.c:59..68`, fábricas das demais famílias; R:`TowerGameController.Vitals.cs:15..18`, `Experience.cs:227`. |
| C4 | **MP fracionário abaixo de1.** Original espera quando o byte inteiro de MP é0. Remake considera exaustão apenas em `MpRaw==0` (e MaxMp>0). Um monstro com128/256MP ainda não é considerado exausto. A alegação de que monstros com exatamente0MP continuam agindo seria incorreta: `Movement` já consulta `MonsterExhausted`. | N:`actor/select_creature_action_and_target.c:115`; R:`TowerGameController.Vitals.cs:13`, `Movement.cs:465`. |
| C5 | **Kewne pode esgotar MP.** O `spend_actor_mp` original preserva ao menos1MP para Kewne e espécie0x39 no modo1. A rota atual `SpendMonsterMp` -> `Leveling.SpendActorMpRaw` apenas limita em0, sem essa exceção. | N:`actor/spend_actor_mp.c:58..71`; R:`TowerGameController.Vitals.cs:27..39`; `../AzureDreams/AzureDreams.Core/Leveling.cs:129..135`. |
| C6 | **Rapidez é movimento adicional, não nova decisão completa.** `ApplyFastMovement` só estende intents Move. `MovementSpeedTurns` reconhece statusSPEED e Picket por espécie, não o talentoQuick de Salamander/outros portadores. Picket não foi reavaliado aqui. Para Salamander, o catálogo/fallback atual já lhe atribuiQuick, mas a consulta ignora isso. O escalonamento nativo completo ainda precisa de rastreamento antes de definir a correção exata. | R:`TowerGameController.Movement.cs:831..889`; `Experience.cs:94..99`; N:fluxo de ações em `actor/advance_actor_action_count.c` e `advance_actor_action_controller.c` (paridade exata não certificada). |
| C7 | **Parte do comportamento comum corresponde.** Chebyshev; alerta por mesma sala ou distância<3 e perda fora da sala a>=6; cura no limiar `HP <= maxHP/(level/2+2)`; prioridade da carne comMP<64 e exceçãoWeadog. Detalhes de desempate/rotas e a cadência de conjuraçãoC1 continuam distintos ou não certificados. | N:`select_creature_action_and_target.c:120..170`, `item/state/update_actor_proximity_flag.c`, `actor/ability_eligibility.c:24`; R:`ActorAI.cs`, `SpeciesAbilities.cs:355..375,518..542`, `FamiliarOrders.cs:682`. |

## Diferenças específicas e prioridades

| ID | Espécie | Comparação confirmada / limite |
|---|---|---|
| S1 | Volcano | Original1/32 quando alerta e Koh a2tiles; remake1/6. O comentário atual identifica uma adaptação para a pedra aparecer mais. Cria pedra comum nos dois; não é uma parede de fogo. N:seletor1028..1062; R:`SpeciesActions.TryEnemySpeciesAction` linha88. |
| S2 | Tyrant | Original sorteia1/32 no seletor mesmo antes do contato, exige alerta e ausência do estadofurioso, e mantém estado0x8000. Remake sorteia só na preparação de um golpe corpo a corpo e substitui por dano×1,3. O multiplicador é provisório, não extraído. N:seletor593..611 e `monster/tyrant/advance_a_timed_actor_animation_applies_completion_effects.c`; R:`MonsterSpecials.PrepareWildStrike`. |
| S3 | Killer | Original sorteia1/64 e seta/limpa estado0x8000; golpe especial força temporariamente o byte de sorte para255 e usa ação de levantar/impacto. Remake sorteia só ao golpear e aplica×1,5; não é o mesmo mecanismo. N:seletor671..681, `monster/killer/update_eligible_actor_action_alt.c`, `advance_directional_lift_effect.c`; R:`MonsterSpecials.PrepareWildStrike`. |
| S4 | Golem | Gatilho1/4, alerta, alinhamento, alcance2..8 e altura<=32 têm equivalentes. Remake resolve projétil usando fórmula compartilhada do gelo, provisória; não porta integralmente o projétil/callback, nem reproduz o gate nativo+0xAE. Não certificar dano por haver o mesmo alcance. N:seletor554..591, `monster/golem/advance_multi_stage_actor_effect.c`; R:`MonsterSpecials.GolemPunchPathClear/ResolveGolemPunch`, `SpeciesAbilities.HitWithProjectile`. |
| S5 | Stealth | Chance1/4 e surgimento invisível1/4 têm correspondência parcial. Seletor original também bloqueia pelo flag de andar4; remake não consulta esse flag. Invisibilidade até atacar/receber dano, desenhada a30%, é provisória. N:seletor708..723, `monster/stealth/create_mode_configured_actor_object.c:58..73`, `dim_and_clear_flagged_effect.c`; R:`MonsterSpecials.SetInvisible/TryVanish/MaybeSpawnInvisible`, `SpeciesActions.cs:93`. |
| S6 | Garuda | Chance1/16, alvo familiar e resistênciaAbduct-proof correspondem em parte. Original examina os dois slots, testa elegibilidade e diferença de altura<33 em cada um. Remake escolhe primeiro o vermelho adjacente e só depois testa sua imunidade: um vermelho imune impede considerar azul vulnerável. Não testa o mesmo limite de altura; reaproveita teleporte de armadilha, sem a sequência nativa de carregar. N:seletor640..669; R:`SpeciesActions.TryGarudaAbduct`. |
| S7 | Manoeva | Original tenta copiar na ausência de alvo normal e examina só o tile da frente, com estado de cópia específico. Remake acrescenta andar>=16/torre2, rolagem1/16 e linha de visão; procura monstros nos8vizinhos e item no próprio tile. A divisão50%/metadeHP é inferida, não certificada no código original. Forma visual da cópia não está portada por esse método. N:seletor1129..1173; R:`SpeciesActions.TryManoevaDisguise/TryManoevaSplit`. |
| S8 | Pulunpa | Original possui especial condicional quandoA7!=0 eA8==0, olhando para Koh no tile à frente, ação0x8009. Não há caminho equivalente nas rotinas atuais de habilidades; usa ataque comum. Não significa que todo ataque nativo do Pulunpa seja especial. Comando próprio de familiar também ausente. N:seletor1091..1105; R:`SpeciesActions.TryEnemySpeciesAction/HasSpeciesCommand`, `SpeciesAbilities.TryWildSpeciesAbility`, `Movement` ataque. |
| S9 | Barong | Original recicla via reação a objeto arremessado e sorteia categoria, depois item, em até16tentativas; remake usa lista plana uniforme e troca imediatamente. Distribuição, gates e parâmetros diferem. A checagem nativa de raridade compara erroneamente o item consigo mesmo: não presumir uma proteção de raridade que o original efetivamente não aplica. N:`actor/effect/effect.c:1298..1308`, `monster/barong/select_random_replacement_item.c:40..97`; R:`SpeciesActions.TryRecycleThrownItem/RollBarongItem`. |
| S10 | Dreamin / Zu / Mandara / Noise / Cyclone | Odds1/2,1/2,1/16,1/16,1/8 correspondem, mas o original consulta vizinho na direção atual. Remake usa alvo escolhido ou busca familiar adjacente; pode selecionar outra direção. Noise ainda exige `HasAnySpell` no alvo. Efeitos/MP têm implementação própria; igualdade de odds não prova igualdade de seleção. N:seletor683..706,725..773,1009..1026,1064..1089; R:`SpeciesAbilities.TryWildSpeciesAbility`, `TryAdjacentPartyFamiliar`. |
| S11 | Zu | Mudança do byte deIA nativo+1 foi mapeada para Aggressive>Direct>Support>Follow>Wait eMixMagic>Follow; essa correspondência é declaradamente inferida. Som e resistência ao latido têm caminhos portados. N:`monster/zu/update_bank_actor_movement.c`; R:`SpeciesAbilities.TryMakeFamiliarPassive/QueueZuRoar`. |
| S12 | Blume | Chance1/4, alvofamiliar adjacente, limite de altura e ausência debrainwash correspondem em parte. Remake aplica duração fixa16; comando próprio do familiar está ausente. A precisão da duração/resistência nativa não foi certificada nesta passada. N:seletor963..991; R:`SpeciesAbilities.QueueBrainwash`, `HasSpeciesCommand`. |
| S13 | Glacier | Chance1/4, alinhamento, alcance2..8 e degraus não descendentes até32 correspondem em parte. Máscara de afinidade elemental original não foi portada; efeito atual usa filtro por lados e fórmula comum simplificada. N:seletor894..961, callbacksdeGlacier; R:`SpeciesAbilities.IceBoulderStep/ResolveIceBoulders/HitWithProjectile` (comentário explícito linha627). |
| S14 | Saber / Snowman | Original reconhece quatro tipos adjacentes0x33..0x36 (fogo/gelo/vento/pedra). Remake `IsObstacleAt` reconhece apenas `_iceBlocks` eRock; demais paredes não estão cobertas por essa ação. Comando de golpe×1,5 é outra simplificação, não certificado como ataque nativo completo. N:seletor993..1007; R:`SpeciesAbilities.IsObstacleAt/QueueObstacleBreak/QueueHeavyStrike`. |
| S15 | U-Boat | Chance1/8 a distância>=2 corresponde ao mergulho. Submerso, original considera ocupante da própria célula, awareness e estadoB5; remake emerge por proximidade<=1 de Koh/estadofrog/exaustão e usa filtros próprios para movimento/dano. Portanto a condição de reaparecer não é equivalente. N:seletor868..892; R:`SpeciesActions.TryEnemySpeciesAction`, `Dive/Surface`, `ItemEffects.BlocksDamage`. |
| S16 | Weadog | Carne1/32, em sala, alerta e familiarMP<64 correspondem em parte; arremesso foi simplificado. O dreno deMP1/4 no golpe é alteração anteriormente pedida; não foi encontrada fonte nativa que o confirme. N:seletor613..638; R:`SpeciesAbilities.QueueMeatThrow`, `Movement.cs:633..634`. |
| S17 | Viper | Busca ovo na mesma sala e efeito de reduzirATK existem dos dois lados. Original seleciona habilidade quando adjacente ao ovo; remake anda sobre ele antes de pegar, por pedido anterior. Usa BFSprópria e preserva ovo para queda na morte. N:seletor813..858, `monster/viper/update_staged_movement_and_restore_actor.c`; R:`ViperEggs.TryViperEggAction`, `SpeciesActions.TryViperGrabEgg`, `MonsterTraits.ResolveViperAttackDowns`. |
| S18 | Kraken | Existe reação de devolver aproximadamente1/4 do dano e o remake a implementa. Original tem gates de flags, item e modo; a correspondência de todos esses bits não foi demonstrada. Classificação: **não certificado**, não um bug confirmado por simples diferença de nomes. N:`effect/screen/change.c:521..523`, `effect/dispatch.c:2010..2065`; R:`Movement.QueueKrakenShock`. |
| S19 | Baloon | Chance1/16 quando ferido junto de Koh e voo para longe correspondem em parte; custo16MP e distânciaManhattan>=33 também. Original usa `select_dungeon_spawn_tile`; remake sorteia coordenadas da grade e filtra, mudando a distribuição dos destinos. N:seletor516..529, `monster/baloon/relocate_entity_after_animation.c:210..254`; R:`SpeciesAbilities.QueueBaloonFlight`. |
| S20 | Naplass | Cochilo1/32 e statusSleep4 têm equivalentes. Spawninicial não: verC3. Guardas nativas de atividade/estado global no início do cochilo não são todas reproduzidas por `NaplassNarcolepsy`. N:seletor860..866, `monster/naplass/start_naplass_status_action.c:21..34`; R:`SpeciesActions.NaplassNarcolepsy`. |

Prioridade sugerida para uma correção posterior: C1/C3 (afetam muitas espécies), S6/S7/S8/S9 (escolhas/ações diferentes), S2/S3/S4/S5 (habilidades provisórias), depois detalhes de alcance/custos/duração. Adaptações solicitadas anteriormente devem ser preservadas até instrução contrária.

## Matriz completa por espécie

`Base` = caminho compartilhado de perseguição/ataque/rotas, comC2/C3/C4 e limitesC7. `Magia` = além da base, aplica-se a diferençaC1. Ausência de um case próprio no seletor **não significa ausência de toda propriedade especial**: talentos e reações são separados.

| ID | Espécie | Padrão comparado e resultado |
|---|---|---|
|01|Hikewne|Base+magia. Sem case especial no seletor; não certificado como IA natural de encontro, pois é familiar/recompensa. C1 e comandos/mixture têm limites próprios.|
|02|Kewne|Base+magia; perda do piso1MP do originalC5. Tutorial/script não equivalem à IA selvagem normal.|
|03|Dragon|Base+magia; proteção contra sequestro aplicada ao alvoGaruda. C1 eS6 impedem paridade integral.|
|04|Kid|Base+magia; mesma família deDragon/proteção. C1/S6.|
|05|Ifrit|Base+magia; resistência a latido no caminho de talentos. C1/S11.|
|06|Flame|Base+magia; mesma família deIfrit. Fogo gráfico não altera o padrãoAI. C1/S11.|
|07|Grineut|Base+magia e proteção contra roubo. Picket não reavaliado. C1.|
|08|Griffon|Base+magia e proteção contra roubo. Picket não reavaliado. C1.|
|09|Saber|Base+magia e quebra de obstáculos. DiferençaS14 eC1.|
|0A|Snowman|Base+magia e quebra de obstáculos. DiferençaS14 eC1.|
|0B|Ashra|Base+magia; sem case próprio deAI no seletor; atributoStrength é dado separado, não novo padrão. C1.|
|0C|Arachne|Base+magia; mesmo padrão compartilhado deAshra. C1.|
|0D|Battnel|Base+magia e cura própria abaixo do limiarC7. HPbaixo não garante equivalência da escolha/custo/cura da magia. C1.|
|0E|Nyuel|Base+magia e cura própriaC7. Ervas enchemMP por pedido anterior, diferente do comportamento padrão de outros monstros. C1.|
|0F|Death|Base+magia; arma intrínseca e poder mágico tratados fora do seletor. C1; fórmulas de combate completas não certificadas.|
|10|Clown|Base+magia; caminho compartilhado, sem especialAI próprio nesse seletor. C1.|
|11|Univern|Base+magia; proteção contra cegueira configurada em talentos. C1.|
|12|Unicorn|Base+magia; mesma família deUnivern. C1.|
|13|Metal|Base+magia; Hard é propriedade defensiva, não um padrão adicional no seletor. C1.|
|14|Block|Base+magia; mesma família deMetal. C1.|
|15|Pulunpa|Base sem magia nativa; especial condicional não portadoS8.|
|16|Troll|Base; ataque deBowGun alinhado com linha livre e até10tiles corresponde em parte. Original miraKoh; remake pode usar alvofamiliar escolhido. Armasmartelo/espada não recebem esse tiro.|
|17|Noise|Base; selamento1/16. SeleçãoS10, proteçãoMagicBind via talentos; não é imunidade genérica a toda magia.|
|18|U-Boat|Base; mergulho1/8 parcialmente correspondente, reaparecimento diferenteS15.|
|19|Baloon|Base; voo de fuga1/16 parcialmente correspondente, destinos diferentesS19.|
|1A|Dreamin|Base; hipnose1/2 com seleção diferenteS10; Sleep-proof configurado.|
|1B|Blume|Base; brainwash1/4 parcialS12; comando próprio ausente.|
|1C|Volcano|Base; pedras1/6 versus1/32S1.|
|1D|Cyclone|Base; anorexia1/8 e conservaçãoMP; seleçãoS10. Comando de cura de apetite existe.|
|1E|Manoeva|Base; cópia e divisão não equivalentes/certificadasS7.|
|1F|Barong|Base; reciclagem com distribuição diferenteS9; GrowthPromoted tratado nos dados/XP.|
|21|Kraken|Base; reação elétrica existente, gates nativos não certificadosS18.|
|22|Weadog|Base; carne1/32 parcial e drenoMPadicionadoS16.|
|23|Stealth|Base; invisibilidade parcialmente portada/provisóriaS5.|
|24|Viper|Base; busca/pegaovo adaptada e reduçãoATKS17.|
|25|Naplass|Base; cochilo1/32/status4 parcialS20; sono inicialC3.|
|26|Zu|Base; latido1/2 e mudançaIA inferidaS10/S11; resistênciaParalysis configurada.|
|27|Mandara|Base; giro1/16 e confusão, escolha de direçãoS10.|
|28|Killer|Base; preparação/golpe especial substituídos por multiplicadorS3.|
|29|Garuda|Base; sequestro1/16, seleção/altura divergentesS6.|
|2A|Glacier|Base; bola de gelo1/4, afinidade não portadaS13.|
|2B|Tyrant|Base; fúria substituída por multiplicador/gatilho no golpeS2.|
|2C|Golem|Base; soco1/4, trajetória/cálculo provisóriosS4.|
|2D|Maximum|Base sem especialAI próprio no seletor. O remake dobra custoMP paraMaximum/Golem; não há essa exceção por espécie em `spend_actor_mp` original. Equivalência total depende também dos custos passados pelos callbacks, não certificada aqui.|
|2E|Frog|Forma de transformação; controle de status/restrições tem rota separada. Proibição de atacar/magia foi pedida pelo usuário; não classificada como bug. Não é certificado como encontro natural.|
|2F|Salamander|Base/configuração especialQuick; `MovementSpeedTurns` não consulta seu talentoC6. Fábrica/callbacknativo completo dessa forma não certificado.|

### IDs adicionais de atores e obstáculos

| IDs | Resultado |
|---|---|
|30Guy /31Ghosh /32Selfi|Atores humanos, não espécies normais de encontro. Ghosh no duelo usa o seletor comum com `soloOpponent` paraKoh; scripts de diálogo fora do escopo. Não foi certificado o duelo inteiro contra o script original.|
|33fogo /34gelo /35vento /36pedra|Obstáculos, não AIdecaça comum. Saber/Snowman não cobrem todos os quatroS14. Geometria e VFX não foram auditados aqui.|
|37Beldo-visão /38Beldo-combate /39Kewne-tutorial|O enumC# termina em37visão, mas o runtime usa38(56) para o chefe. Beldo combate usa alvoKoh, arma intrínseca32 e encerramentoKewne por script. Não há evidência nesta auditoria para declarar boss script/dano integralmente igual; classificado separadamente, não como monstro comum sem diferenças.|

## Familiares e alterações anteriores

Comparados os gates comuns de ordens e caminhos de comandos especiais. Pulunpa/Blume não têm comandos especiais equivalentes completos; Manoeva é provisório; Tyrant/Killer/Golem/Stealth usam as mesmas simplificações acima. A ordem atualKoh->familiares->monstros, imunidades compartilhadas comKoh, Nyuel recarregado por ervas, Viper pegando ovo ao pisar e drenoMPdoWeadog são pedidos/adaptações previamente registrados. A ordem visual do menuChangeAI não deve ser confundida com o byte original0..4 usado pelo latidoZu.

## Validação e limites

- Conferência por leitura dos seletores e callbacks citados, catálogo e chamadas atuais. Sem alterações emC#, assets, cenas, saves ou configurações.
- Não se certificam porcentagens/duração/fórmulas não sustentadas por fonte, nem todos os detalhes de animação/áudio.
- Relatório de verificações isoladas e hashes das fontes: `Validation/MonsterBehaviorAudit/`.
- A matriz foi checada:46IDs únicos, Picket ausente. A fixture suplementar foi preparada, mas **não executada**, pois o Editor estava emPlay. Não se controlou a partida nem se recompilou durante ela. Estado do Editor sem falha de compilação; erro antigo de fixtureSequentialTurns já existente, sem erro novo desta auditoria.
- Graphify consultado; falhou ao iniciar por `uv trampoline failed to canonicalize script path`. Relatório local do grafo consultado na exploração paralela.


## Retificação da leitura das chances (2026-12-05)

`actor/state/roll_actor_flag_once.c` marca `flags14 & 0x8000` e sorteia uma vez por ator; o resultado fica no bit0x100 de `action_state_flags`. As referências a “por turno” nas notas anteriores não se aplicam a esse helper. Isso inclui Tyrant, Killer, Golem, Stealth, Volcano, Glacier, U-Boat, Naplass, Garuda e as habilidades direcionais que o usam. A mesma regra já existente do Picket foi preservada. A probabilidade de magia também possui seu próprio latch `flags14 & 0x10000` em `ability_eligibility.c`.

Correções aplicadas e limites de paridade: `MonsterAiCorrections.md`. Não interpretar a correção dos valores como certificação integral das 46 espécies.
