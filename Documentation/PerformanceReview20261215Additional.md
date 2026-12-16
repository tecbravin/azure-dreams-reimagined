# Performance — revisão adicional após caches (15/12/2026)

Auditoria inicial estática; implementação das três prioridades registrada abaixo. Sem Play, build,
saves, perfil de aparelho ou ganho FPS medido. Editor/Pipeline segue sem conexão.
Índice consultado, Graphify CLI falhou no uv. Não repete como pendentes caches
de minimapa/depth, índice de portas e manutenção parcial de buckets já aplicados.

## 1. Evitar leitura GPU para medir altura dos moradores

`RetailTownResidentSpriteView.cs:257–302`, VisibleBodyHeight: quando a textura é
legível usa GetPixels32 do atlas inteiro; quando não é, cria RenderTexture do
tamanho do atlas, faz Blit e ReadPixels síncrono de um quadro. O resultado é
cacheado por instância, mas Awake reinicia `_visibleBodyHeight`; a retomada da
arte e mudança de estilo podem exigir outra medição. Usado na piscina (:324)
e no enquadramento do prólogo (`Prologue.cs:603`). Não ocorre todo frame.

Proposta: exportar a altura opaca por quadro/banco nos metadados JSON, medida
offline. Aplicar PPU/escala no runtime; fallback atual só para bancos antigos.
Alternativa menor: renderizar só o retângulo relevante e compartilhar a medida
em pixels por atlas/quadro, sem cachear uma altura em mundo que ignora escala.
Validar criança no prólogo, moradores na água, HD/Classic, troca de banco e
escala. Medir tempo de GPU readback e memória temporária na primeira visita.

## 2. Agrupar limpeza de donos e evicção de texturas

`StreamedTextures.cs:745–781`: TrimLoadedToBudget começa por
PruneDestroyedOwners, que percorre Loaded, OwnerWaiters e OwnerKeys. Os métodos
ReleaseOwner (:977–994) e ReleaseOwnerPath (:997–1013) chamam esse trim em cada
liberação. Suspender vários moradores ou liberar várias expressões pode repetir
as varreduras globais no mesmo quadro, mesmo estando abaixo do orçamento.

Proposta: continuar removendo imediatamente a lease solicitada e cancelando
trabalho sem dono, mas agrupar a limpeza de donos destruídos/trim em um ponto
por quadro ou lote. Manter caminho imediato para admitir trabalho novo sob
pressão; nenhuma textura em uso pode ser expulsa. Guardar revisão suja para
evitar varredura quando nenhum dono/entrada mudou. Medir primeiro quantas
varreduras ocorrem numa troca de sala e ao sair de área cheia de moradores.

## 3. Limitar também os caches de GUIStyle de CrispText

`TowerGameController.CrispText.cs:17,108,161–166,284–301`: CrispStyles guarda
pares (GUIStyle fonte, tamanho) e CrispButtonTextStyles guarda o estilo do
botão. Não há limite/remoção explícitos nesses dois dicionários. Os caches
limitados de InventoryLayout (:27–56) criam GUIStyles derivados; removê-los ali
não libera os estilos que continuam como chave/referência em CrispText.
Isso é retenção possível confirmada pela estrutura, não um vazamento medido
nem prova de crescimento infinito numa partida comum.

Proposta: orçamento/LRU também para esses dois caches, ou estilos estáveis por
janela com invalidação ao trocar fonte/escala. Não limpar tudo ao atingir o teto.
Verificar por contagem de entradas após abrir/fechar telas repetidamente e
trocar idiomas, resolução e tamanho do texto; medir GC/objetos GUIStyle.

## Complementos menores / já conhecidos

- PresentFrame de moradores (:357–373) soma os ticks da sequência e percorre
  entradas a cada LateUpdate visível. Guardar duração total e limites por
  sequência no carregamento elimina trabalho repetido, mas são listas pequenas:
  prioridade baixa sem perfil de multidão.
- `_floorTwoArtHold` em FramePacing.cs:178–191 permanece sem liberação explícita;
  candidato antigo, não descoberta nova. Não remover a pré-carga sem testar a
  chegada do andar 2 e o fallback quando a rede atrasa.
- A máscara de roupa das dançarinas é opt-in e executada só nos quatro atores,
  mas adicionou um teste ao shader compartilhado. Conferir GPU em mobile antes
  de expandir essa solução para outros personagens.

## Ordem recomendada

Instrumentar primeira visita à piscina/prólogo, troca de sala com muitos donos
e repetição das telas de inventário. Aferir CPU/GPU, P95/P99, GC e memória antes
de escolher entre metadados de altura, liberação em lote e limites de estilos.
Essas alterações precisam preservar o comportamento e a prontidão dos assets;
não é necessário reduzir animações/IA ou a qualidade visual para implementá-las.

## Implementação (15/12/2026)

- VisibleBodyHeight consulta `frameOpaqueTopPixels` por quadro, aplicando o pivô, PPU e escala reais do sprite. Bancos antigos/customizados sem medidas válidas usam a estimativa local de 42 px; não há Blit/ReadPixels/GetPixels32 nessa consulta. A ferramenta `Tools/build_resident_visible_heights.py` gera as medidas Classic/HD e oferece `--check`. Reexecutar após regenerar arte/layout.
- ReleaseOwner/ReleaseOwnerPath removem leases e cancelam esperas órfãs imediatamente; apenas limpeza global/trim é agrupada no Pump (máximo uma solicitação de liberação por quadro). Admissão sob pressão continua forçando limpeza imediata, e texturas protegidas/preserveKey continuam retidas. Contadores OwnerPrunePasses/ReleaseTrimPasses permitem aferir passes.
- CrispStyles tem limite 4096/lote512; CrispButtonTextStyles 1024/lote128. O LRU promove hits e remove só o lote antigo, conservando os demais estilos.

Validação em `Validation/PerformanceAdditional`: cache real + scheduler/guarda extraídos (10.008 checks), métodos reais de lease/prune/trim com stubs Unity (13 checks), método de altura real com stubs (9 checks), sintaxe Roslyn de quatro scripts sem erros. Isso não substitui compilação/Console/GPU Unity, indisponíveis por falta de Editor/Pipeline acessível. Nenhum Play/build/save ou ganho de FPS medido. Próximo: compilar no Editor, conferir piscina/prólogo/troca Classic/HD e medir primeira visita, trocas de sala e menus repetidos (P95/P99, GC e memória) no aparelho.


Cobertura final da geração de altura: 195 bancos (83 Classic/112 HD), 4.481 quadros. `--check` passou sem diferenças; amostras independentes GDI Classic e segundo decoder BC3 HD passaram (Height/README.md). Demais campos JSON e metas195 preservados (metadata-preservation.json). 26 casos usam fallback42px:25bancosClassic sem PNG correspondente e HD roost.bytes cujo tamanho não permite inferir mipchain; resolver a fonte/formato deste último antes de medir sua altura, sem inventar metadados. Índice regenerado546C#/388Python; Graphify continua uvfalha.
