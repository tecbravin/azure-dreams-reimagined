# Espanhol — 2026-12-11

O seletor percorre inglês, português brasileiro, espanhol, alemão e francês. O
espanhol foi redigido localmente a partir do conteúdo do remake; não é uma
tradução oficial. O catálogo `Resources/Localization/Spanish.json` contém 3.116
entradas, incluindo descrições do livro da Weedy e nomes/descrições da Loja Geral.

`GameLanguage.Spanish.cs` carrega o catálogo uma vez por sessão pelo `AssetMode`.
As falas são traduzidas antes do efeito de escrita; nomes personalizados e teclas
remapeadas são preservados. Modelos dinâmicos são reconhecidos por textos literais
e ordenados pela especificidade para evitar que um modelo curto absorva outro.
As resoluções têm cache limitado. Logs são traduzidos antes da quebra de linhas;
o cache da quebra identifica o idioma. Os caminhos comuns de texto/botões também
resolvem textos legados. Prólogo, cidade, Beldo e retorno para casa usam a voz do
personagem.

Há 277 variantes formais, aplicadas somente a Ghosh, Dr. Hal, Jorda e Beldo. Outros
personagens usam o texto corrente. O mesmo tratamento funciona quando uma fala já
passou pelo tradutor genérico antes de chegar ao apresentador de diálogos.

O aviso inicial de download, orientação e instrução do iPhone também reconhecem
espanhol. A seleção persistida é repassada ao navegador para a próxima abertura.

## Validação

- 3.116 traduções exatas, 413 modelos preenchidos e 554 caminhos formais passaram
  no Editor parado; os 110 caracteres usados existem na fonte.
- Os testes `GameLanguageTests` passaram: seletor/ciclo, voz e nomes.
- Extração final: 3.147 fontes identificadas, com 99 nomes próprios preservados;
  nenhuma frase identificada ficou sem tradução.
  As entradas adicionais incluem textos de menus e aliases úteis.
- Modelos, tags e variantes formais passaram no verificador offline. A prévia
  espanhola das configurações foi inspecionada. JavaScript passou na verificação
  sintática do Node.

Evidência: `Validation/SpanishLocalization`. Extração em
`Tools/extract_localization_sources.py`; consolidação local em
`Tools/merge_spanish_catalog.py`. As fontes de tradução e lotes revisados ficam em
Validation; o catálogo final em Resources é o arquivo usado no jogo.

O contador de fontes não certifica todas as situações dinâmicas possíveis: o
extrator cobre chamadas explícitas e esquemas JSON conhecidos. Não houve Play,
build, alteração de saves, teste físico em celular ou revisão humana de todas as
cenas. Novos textos precisam ser adicionados ao catálogo.
