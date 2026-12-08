# Mínimo dos atributos

Regra do remake solicitada em 2026-12-07: atributos de personagens devem ter mínimo1. HP e MP atuais continuam recursos que podem chegar a0. Identificadores, XP, estados, deslocamentos e modificadores assinados não são atributos e mantêm suas representações.

A aplicação acontece antes da conversão para byte, evitando tanto zero quanto wrap de números negativos. Inicialização, evolução, mudança de nível, fusão, itens e retorno à cidade usam AttributeByte(1..255) para ATK/DEF (base/atual/efetivo), agilidade, sorte, acerto, HP/MP base e máximos. RestoreActor normaliza registros antigos ao carregar sem gravar o save; as fronteiras de combate e armadilhas também normalizam o alvo. ActorDefinition e força final dos equipamentos têm mínimo1, preservando o modificador assinado e o bônus0 de um slot vazio.

DodgeByte0 é um seletor do cálculo nativo por sorte, não uma evasão0: é preservado. As chances finais de crítico e esquiva são limitadas a1%..100% pelo ajuste racional MinimumCombatChanceAdjustment. O combate suplementa apenas a falha da esquiva nativa quando sua chance é menor que1%; chances maiores não recebem outro sorteio. Incapacitação (sono, paralisia etc.) continua impedindo esquiva pelas regras próprias do estado. Modificadores negativos de equipamento/proteção continuam aplicados até esse piso.

O Core.dll não foi alterado; os limites pertencem à integração do jogo Unity. Atual HP/MP, XP, flags, IDs e bytes de status não são normalizados. Não foi executada partida nem gravado PlayerPrefs.

Validação: compilação0erros/0avisos,126 verificações isoladas aprovadas, incluindo queda99→1 para5 espécies com atributos inicialmente1 eHP/MP0; regressõesStench172 eItemStat10 aprovadas. Sorteios reais do ajuste,20mil por taxa comRNGisolado:191 esquivas e199 críticos (~1%). Sem teste em partida ou build.

Console na checagem final passou a repetir NullReferenceException em MonsterTurnSpriteView.Beldo.cs:192/LateUpdate, caminho visual preexistente e nao modificado nesta tarefa (ja documentado em WarmingEggHD). Nao corresponde a erro de compilacao nem a fixture de atributos; nao controlada partida para reproduzir.
