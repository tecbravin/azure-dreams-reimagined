# Revisão de falas em português brasileiro — 2026-12-11

Esta continuação ajustou 117 trechos em HomeResidents, AmbientTown e
TownStoryServices: Wreath, Weedy, moradores, Patty, Mia e Fur. O foco foi reduzir
traduções literais, repetições e construções artificiais, mantendo o sentido e
as diferenças entre as personagens. As falas de Ghosh que aparecem nessas
cenas foram preservadas; Dr. Hal, Jorda e Beldo não foram alterados.

Exemplos desta passagem:

- Morador: “Tudo no cardápio é delicioso, então não há risco em pedir nada.”
  passou a “Tudo no cardápio é uma delícia. Não tem como errar no pedido.”
- Patty: “Vamos ver, o que eu devo fazer.” passou a
  “Deixa eu ver... o que vou preparar?”
- Fur: “meu coração falha uma batida” passou a
  “meu coração até perde o ritmo”.

Validation/PortugueseReview2/Before guarda o estado anterior desta passagem;
final-result.json lista cada alteração. Validate.py confirmou que apenas
strings mudaram, com placeholders, números, tags e 34 chamadas de falas formais
preservados. Nenhuma chave inglesa identificada no corpus foi modificada.
Uma duplicação de {name} encontrada durante a revisão foi corrigida antes da
validação final.

A compilação passou e o Console atual ficou sem erros ou avisos. Não houve
Play Mode, build, escrita de saves ou conferência de todas as cenas em partida.
Esta rodada não representa uma revisão integral de todos os textos do jogo.
Graphify CLI falhou com uv trampoline failed to canonicalize script path.
