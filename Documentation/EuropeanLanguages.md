# Alemão e francês — 2026-12-11

O seletor percorre English → Português (Brasil) → Español → Deutsch → Français.
Clique, confirmar e direita avançam; esquerda volta. A preferência continua em
ad_language. Nomes personalizados e teclas remapeadas são preservados.

## Texto oficial PAL

A fonte fornecida pelo dono, ../Azure Dreams (Europe) (En,Fr,De).bin, foi lida
localmente, sem modificar o disco. Tools/align_pal_dialogues.py alinha instruções
dos roteiros ingleses, alemães e franceses, exige âncoras estruturais dos dois
lados e exclui correspondências ambíguas. A decodificação trata os caracteres
latinos específicos da versão PAL. Quebras de layout e largura tipográfica são
normalizadas; o texto oficial é preservado.

Resources/Localization/EuropeanPAL.json contém 1.016 correspondências:
897 da cidade, 74 da torre e 45 do final com Beldo. Cada entrada guarda arquivos,
offsets e banco de origem; os hashes das fontes também estão no catálogo.
Foram examinados os 49 bancos da cidade, falas dos residentes nos executáveis
e regiões de diálogo da torre/final. Páginas fragmentadas do restaurante com
segmentação incompatível foram excluídas para evitar duplicação de frases.

O catálogo oficial tem prioridade sobre EuropeanMenu, que contém traduções
novas das opções e recursos acrescentados pelo remake. Falas modificadas pelo
remake e textos sem correspondência segura continuam usando o inglês quando
não existe uma tradução nova. Isto não certifica tradução integral de todas
as tabelas e situações do jogo. O texto alemão original troca os nomes
Big Kim/Little Kim em certas falas; a extração conserva essa particularidade.

## Validação

No Editor parado, 4.064 consultas exatas e 4.064 consultas pelo apresentador de
diálogos passaram nos dois estilos gráficos, cobrindo os dois idiomas. Os 89
caracteres distintos do catálogo existem na fonte. Os quatro testes
GameLanguageTests passaram, incluindo as páginas combinadas do nascimento,
seleção dos cinco idiomas, nomes e voz formal espanhola. As lições novas do
Jorda com remapeamento e as prévias de opções foram verificadas anteriormente.

Evidências em Validation/EuropeanPAL e Validation/FourLanguages. Não houve
Play, build, alteração de saves ou teste em aparelho. A consulta Graphify CLI
falhou com uv trampoline failed to canonicalize script path.
