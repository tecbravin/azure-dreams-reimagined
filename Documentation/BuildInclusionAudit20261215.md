# Arquivos incluídos sem uso / redundâncias — 15/12/2026

Auditoria de fontes e políticas de build. Após autorização, cinco PNGs sem uso foram arquivados com seus .meta (ver atualização ao fim).
Editor/Pipeline indisponível: não foi produzido BuildReport nem inspecionado um
player final. Tamanhos abaixo são dos arquivos fonte, não estimativas da RAM ou
do player comprimido. Evidência reproduzível em Validation/BuildInclusionAudit/results.json.
Índice consultado; Graphify CLI falhou com uv trampoline.

## Sem uso no fluxo de carregamento atual: cinco PNGs

Em `Assets/StreamingAssets/Monsters/Community/`:

| Arquivo | Bytes |
|---|---:|
| monster_07_idle.png | 4.660 |
| monster_08_idle.png | 3.932 |
| monster_26_idle.png | 3.375 |
| monster_29_idle.png | 4.592 |
| monster_2c_idle.png | 40.308 |
| Total | 56.867 |

O manifesto possui 322 arquivos de ação distintos, mas a pasta tem 327 PNGs.
Para essas cinco espécies, a ação idle aponta ao arquivo walk. O carregador em
`MonsterTurnSpriteView.cs:320–352` pede exclusivamente `action.file` do manifesto;
não monta nomes `_idle.png`. A outra busca Community em `TowerGameController.cs`
e `MonsterTurnSpriteView.cs` é por Resources, sem esse sufixo, não por esses PNGs.

StreamingAssets é copiado para o player. O pós-processamento
`Tools/dedupe_webgl_media.cjs:55–75` deduplica os arquivos do manifesto e apaga
apenas seus aliases; não limpa PNGs antigos fora do manifesto. Assim, esses cinco
arquivos permanecem elegíveis para cópia, sem consumidor atual encontrado.
Recomendação: excluir apenas da saída do build ou arquivar com .meta fora de
Assets, e impedir o gerador de deixar esses resíduos. Não apagar as folhas walk.

## Dançarinas: quatro bancos com uso real, manter

`Resources/BaseGameData/Town/Residents/Retail/odori1.bytes` até `odori4.bytes`
continham quatro arquivos byte a byte idênticos (546.227 bytes cada). Os quatro
personagens são usados na dança da Vivian; o dono confirmou que devem ter
cores diferentes. Não são assets sem uso e nenhum foi arquivado.

A correção agora aplica dourado/vermelho/azul/verde por renderer, em ambos os
estilos, sem recolorir pele/cabelo ou duplicar texturas. A ordem de cores é uma
adaptação: os construtores extraídos compartilham CLUT+4 e a atribuição original
por NPC não foi decodificada. Conteúdo idêntico não justifica remover esses
bancos antes de preservar suas chaves, layouts e comportamento.

## Arquivo sem uso aparente, inclusão não confirmada

`Assets/AzureDreams/Resources/tinified.zip`, 3.402.125 bytes, não tem consumidor
por nome nem referência GUID encontrada. Seu .meta é DefaultImporter, não um
TextAsset. Extensão desconhecida em Resources não prova que o conteúdo vá para
os dados do player. É candidato a arquivamento, mas não foi somado à economia
de build. Confirmar AssetDatabase/BuildReport antes de atribuir custo a ele.

## Falsos positivos evitados

- Os 1.822 blobs HD em StreamingAssets possuem entrada no manifesto: nenhum
  órfão encontrado. Isso comprova registro, não execução de todas as rotas.
- As 42 cenas de interiores são carregadas por SceneManager.LoadSceneAsync
  em Interiors.cs:82–112. EditorBuildSettings habilita 45 cenas no total.
  ReimaginedDemo é a entrada real; não remover pelo nome. Monsbaiya/MonsterTower
  também estão acessíveis no seletor de cenas de depuração.
- Cenas de recuperação/testes não estão habilitadas; asmdefs de testes têm
  restrições UNITY_INCLUDE_TESTS/UNITY_EDITOR. ArtExperiments e Validation ficam
  fora de Assets e não são incluídos automaticamente por Unity.
- Retratos podem ser usados na galeria mesmo sem diálogo associado. Os índices
  GalleryFiles/media_overlay e os carregamentos dinâmicos precisam ser respeitados.
- Foram encontrados 5,50 MiB de cópias idênticas nas fontes Resources/Streaming,
  mas parte já é eliminada por WebStreamedTextureDeduplication e
  dedupe_webgl_media.cjs no WebGL. Não contar esse total como economia nova.

## Próxima verificação

Gerar build com DetailedBuildReport no Editor disponível, cruzar PackedAssets
e bundles adiados, verificar a saída StreamingAssets e comparar tamanhos finais
após retirar os cinco resíduos e deduplicar os blobs locais. A auditoria não
considera ausência de referência textual como prova geral de asset sem uso.


## Arquivamento e correção — 15/12/2026

Os cinco PNGs Community da tabela foram movidos, com .meta, para
`../Old Files/Build unused 2026-12-15/Assets/StreamingAssets/Monsters/Community/`.
Hashes foram conferidos após a mudança; moved.json registra destinos.
Quando o arquivamento chegou ao ZIP, ele e o .meta já não estavam em Assets;
não foi encontrado no destino Old Files, portanto não foi declarado como movido.
O arquivo binário não está no HEAD do Git para recuperação. Não se sabe a causa
da ausência; a auditoria não atribui essa remoção a nenhuma operação específica.

As dançarinas permanecem no pacote base. Validação CPU da paleta e sintaxe C#
passaram; compilação do shader/Editor e a cena completa ainda precisam ser
conferidas quando o Pipeline estiver disponível. Nenhum Play/save foi usado.
